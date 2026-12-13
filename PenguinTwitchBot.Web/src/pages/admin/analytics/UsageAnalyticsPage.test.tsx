import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { normalizePageRoute } from '../../../api/analyticsAdminApi';
import { UsageAnalyticsPage } from './UsageAnalyticsPage';

function renderPage() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter initialEntries={['/tools/analytics']}>
          <UsageAnalyticsPage />
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function json(body: unknown, status = 200) {
  return Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));
}

function bootstrap() {
  return json({
    applicationTitle: 'Test Bot',
    streamOnline: true,
    twitchServiceStatus: 'Connected',
    sessionRevoked: false,
    currentVersion: '1.0.0',
    upgradeAvailable: false,
    supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
    user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
    features: {},
    themePreference: { themeId: 'default', isDarkMode: true },
  });
}

type Handler = (url: string, init?: RequestInit) => Promise<Response> | undefined;

function mockFetch(handler: Handler) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (url.includes('/api/v1/app/bootstrap')) return bootstrap();
    return handler(url, init) ?? json({}, 404);
  });
}

const commandsSummary = {
  area: 'Commands',
  enabled: true,
  from: '2026-11-12',
  to: '2026-12-11',
  categories: [
    { category: 'Command', total: 12, topItems: [{ name: 'hello', count: 9 }, { name: 'helo', count: 3 }] },
    { category: 'CommandDenied', total: 0, topItems: [] },
    { category: 'CommandCooldown', total: 0, topItems: [] },
    { category: 'Reward', total: 2, topItems: [{ name: 'Hydrate', count: 2 }] },
  ],
  daily: [{ day: '2026-12-10', count: 14 }],
  topViewers: [{ name: '101', displayName: 'Alice', count: 10 }],
  unused: [
    { label: 'Commands nobody used', items: ['quiet'] },
    { label: 'Typed but not a command (typos?)', items: ['helo'] },
  ],
};

const settings = { commands: true, emotes: true, games: true, actions: true, fishing: true, pageViews: true, retentionDays: 365 };

afterEach(() => vi.restoreAllMocks());

describe('UsageAnalyticsPage', () => {
  it('shows totals, top items, the trend and never-used lists', async () => {
    mockFetch((url) => (url.includes('/admin/analytics/summary/Commands?days=30') ? json(commandsSummary) : undefined));
    renderPage();

    expect(await screen.findByText('Commands nobody used')).toBeInTheDocument();
    expect(screen.getByText('quiet')).toBeInTheDocument();
    expect(screen.getAllByText('Channel Point Redemptions').length).toBeGreaterThan(0);
    expect(screen.getByText('Hydrate')).toBeInTheDocument();
    expect(screen.getAllByTestId('trend-bar')).toHaveLength(30);
    const day = new Date('2026-12-10T00:00:00Z');
    const short = day.toLocaleDateString(undefined, { timeZone: 'UTC', month: 'short', day: 'numeric' });
    const full = day.toLocaleDateString(undefined, { timeZone: 'UTC', month: 'short', day: 'numeric', year: 'numeric' });
    expect(screen.getByText(`14 total | Peak 14 on ${short}`)).toBeInTheDocument();
    expect(screen.getByLabelText(`${full}: 14`)).toHaveTextContent('14');
  });

  it('shows emote images when the emote is known', async () => {
    mockFetch((url) =>
      url.includes('/admin/analytics/summary/')
        ? json({
            ...commandsSummary,
            area: 'Emotes',
            categories: [{ category: 'Emote', total: 5, topItems: [{ name: 'LUL', count: 4, imageUrl: 'https://img/lul.png' }, { name: 'Mystery', count: 1, imageUrl: null }] }],
            unused: [],
          })
        : undefined
    );
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Emotes' }));

    const row = (await screen.findByText('LUL')).closest('tr')!;
    const image = row.querySelector('img')!;
    expect(image).toHaveAttribute('src', 'https://img/lul.png');
    fireEvent.error(image);
    expect(image).not.toBeVisible();
    expect(screen.getByText('Mystery').closest('tr')!.querySelector('img')).toBeNull();
  });

  it('refetches with the chosen date range', async () => {
    const spy = mockFetch((url) => (url.includes('/admin/analytics/summary/Commands') ? json(commandsSummary) : undefined));
    renderPage();
    await screen.findByText('Commands nobody used');

    fireEvent.click(screen.getByText('7 days'));

    await waitFor(() => expect(spy.mock.calls.some(([u]) => String(u).includes('summary/Commands?days=7'))).toBe(true));
  });

  it('opens a viewer drill-down', async () => {
    mockFetch((url) => {
      if (url.includes('/admin/analytics/summary/')) return json(commandsSummary);
      if (url.includes('/admin/analytics/viewer/101')) {
        return json({ userId: '101', displayName: 'Alice', from: '2026-11-12', to: '2026-12-11', categories: [{ category: 'Minigame', total: 4, topItems: [{ name: 'Plinko', count: 4 }] }] });
      }
      return undefined;
    });
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Alice (10)' }));

    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('Usage for Alice')).toBeInTheDocument();
    expect(await within(dialog).findByText('Plinko')).toBeInTheDocument();
    expect(within(dialog).getByText('Games Played')).toBeInTheDocument();
  });

  it('warns when tracking is off and shows an empty state', async () => {
    mockFetch((url) =>
      url.includes('/admin/analytics/summary/')
        ? json({ ...commandsSummary, enabled: false, categories: commandsSummary.categories.map((c) => ({ ...c, total: 0, topItems: [] })), daily: [], topViewers: [], unused: [] })
        : undefined
    );
    renderPage();

    expect(await screen.findByText('Tracking is off for this area')).toBeInTheDocument();
    expect(screen.getByText('Nothing recorded in this range yet.')).toBeInTheDocument();
  });

  it('shows an error with retry before any empty state', async () => {
    let calls = 0;
    mockFetch((url) => {
      if (!url.includes('/admin/analytics/summary/')) return undefined;
      calls += 1;
      return calls === 1 ? json({ title: 'Boom' }, 500) : json(commandsSummary);
    });
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: /retry/i }));

    expect(await screen.findByText('Commands nobody used')).toBeInTheDocument();
    expect(screen.queryByText('Nothing recorded in this range yet.')).not.toBeInTheDocument();
  });

  it('saves area toggles and retention from the settings tab', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/admin/analytics/summary/')) return json(commandsSummary);
      if (url.endsWith('/admin/analytics/settings')) {
        return init?.method === 'PUT' ? json({ ...settings, emotes: false, retentionDays: 90 }) : json(settings);
      }
      return undefined;
    });
    renderPage();

    fireEvent.click(await screen.findByRole('tab', { name: 'Settings' }));
    fireEvent.click(await screen.findByRole('switch', { name: /Emotes/ }));
    const days = screen.getByLabelText(/Days To Keep/);
    fireEvent.change(days, { target: { value: '90' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));

    await waitFor(() => {
      const put = spy.mock.calls.find(([u, i]) => String(u).endsWith('/admin/analytics/settings') && i?.method === 'PUT');
      expect(JSON.parse(String(put?.[1]?.body))).toEqual({ ...settings, emotes: false, retentionDays: 90 });
    });
    expect(await screen.findByText('Usage analytics settings saved.')).toBeInTheDocument();
  });
});

describe('normalizePageRoute', () => {
  it('replaces ids and unsafe segments', () => {
    expect(normalizePageRoute('/')).toBe('/');
    expect(normalizePageRoute('/viewplaylist/3f2a1b4c-1234-4abc-9def-0123456789ab')).toBe('/viewplaylist/:id');
    expect(normalizePageRoute('/blacklist/42')).toBe('/blacklist/:id');
    expect(normalizePageRoute('/fishing/some%20thing/')).toBe('/fishing/:param');
  });
});
