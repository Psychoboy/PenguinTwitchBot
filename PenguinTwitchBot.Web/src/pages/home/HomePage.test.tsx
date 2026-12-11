import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { NotFoundPage } from '../NotFoundPage';
import { HomePage } from './HomePage';

const hubHandlers = vi.hoisted(() => new Map<string, (...args: unknown[]) => void>());

vi.mock('../../realtime/useYtHub', () => ({ useYtHub: () => {} }));
vi.mock('../../realtime/SignalRProvider', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../realtime/SignalRProvider')>();
  return {
    ...actual,
    useHubEvent: (eventName: string, handler: (...args: unknown[]) => void) => {
      hubHandlers.set(eventName, handler);
    },
  };
});

function renderWithProviders(ui: React.ReactElement, path = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter initialEntries={[path]}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function json(body: unknown, status = 200) {
  return Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));
}

function bootstrap(roles: string[], features: Record<string, boolean>) {
  return json({
    applicationTitle: 'Test Bot',
    streamOnline: true,
    twitchServiceStatus: 'Connected',
    sessionRevoked: false,
    currentVersion: '1.0.0',
    upgradeAvailable: false,
    supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
    user: { isAuthenticated: roles.length > 0, userId: 'u1', username: 'User1', roles },
    features,
    themePreference: { themeId: 'default', isDarkMode: true },
  });
}

const catalog = [
  ['giveaway', 'Giveaway', false, false, false, false],
  ['streamer-tools', 'Streamer Tools', false, false, false, true],
  ['stream-schedule', 'Stream Schedule', false, false, false, false],
  ['song-requests', 'Song Requests', true, true, false, false],
  ['top-requested-songs', 'Top Requested Songs', true, false, true, false],
  ['counters', 'Counters', true, false, false, false],
  ['top-subscribers', 'Top Subscribers', true, false, false, false],
  ['live-games', 'Live Games', true, false, false, false],
].map(([type, displayName, supportsTitle, supportsSongLimit, supportsMonths, streamerOnly]) => ({
  type,
  displayName,
  description: `${displayName} description`,
  supportsTitle,
  supportsSongLimit,
  supportsMonths,
  streamerOnly,
}));

function widget(id: string, type: string, extra: Record<string, unknown> = {}) {
  return { id, type, title: null, songLimit: null, months: null, subscriberMetricMode: null, counters: [], ...extra };
}

function layout(revision = 'rev-1', widgets = defaultWidgets()) {
  return { widgets, revision, catalog };
}

function defaultWidgets() {
  return [
    widget('w-tools', 'streamer-tools'),
    widget('w-schedule', 'stream-schedule'),
    widget('w-songs', 'song-requests', { title: 'Up Next', songLimit: 2 }),
    widget('w-counters', 'counters', {
      title: 'Run Stats',
      counters: [
        { counterType: 'death', counterName: '', customLabel: null },
        { counterType: 'generic', counterName: 'wins', customLabel: 'Wins' },
      ],
    }),
    widget('w-giveaway', 'giveaway'),
    widget('w-games', 'live-games'),
  ];
}

const counters = {
  currentGame: 'Elden Ring',
  items: [
    { counterType: 'death', counterName: 'death', label: 'Deaths', value: 12 },
    { counterType: 'generic', counterName: 'wins', label: 'Wins', value: 3 },
  ],
};

const songState = {
  currentSong: null,
  queue: [
    { songId: 'a', title: 'Song A', duration: '3:00', requestedBy: 'alice' },
    { songId: 'b', title: 'Song B', duration: '4:00', requestedBy: 'bob' },
    { songId: 'c', title: 'Song C', duration: '5:00', requestedBy: 'carol' },
  ],
  recentlyPlayed: [],
  songRequestCommandName: 'sr',
};

const giveawayState = {
  featureEnabled: true,
  isClosed: false,
  pointTypeName: 'Tickets',
  broadcasterName: 'streamer',
  prize: 'Steam Gift Card',
  imageUrl: null,
  prizeAdditionalDetailsHtml: '',
  entrantsCount: 1,
  entriesCount: 2,
  twitchEventsBonusEnabled: false,
  ticketsPerSub: 0,
  bitsPer100: 0,
  passiveEarningsHtml: '',
  rulesHtml: '',
  cooldownsHtml: '',
  termsHtml: '',
  bonus: { enabled: true, pointTypeName: 'Pasties', streamOnline: false, alreadyClaimed: false },
  viewerEntry: null,
};

type Handler = (url: string, init?: RequestInit) => Promise<Response> | undefined;

function mockFetch({
  roles = ['Streamer'],
  features = {},
  handler,
  layoutResponse = () => json(layout()),
}: {
  roles?: string[];
  features?: Record<string, boolean>;
  handler?: Handler;
  layoutResponse?: () => Promise<Response>;
} = {}) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    const custom = handler?.(url, init);
    if (custom) return custom;
    if (url.includes('/api/v1/app/bootstrap')) return bootstrap(roles, features);
    if (url.endsWith('/api/v1/homepage/layout') && (init?.method ?? 'GET') === 'GET') return layoutResponse();
    if (url.includes('/api/v1/homepage/schedule'))
      return json([{ title: 'Boss Rush', start: '2026-12-12T20:00:00Z', end: '2026-12-12T23:00:00Z' }]);
    if (url.includes('/api/v1/homepage/widgets/w-counters/counters')) return json(counters);
    if (url.includes('/api/v1/song-requests')) return json(songState);
    if (url.includes('/api/v1/giveaway')) return json(giveawayState);
    if (url.includes('/api/v1/live-games'))
      return json({ anyInteractiveFeatureEnabled: false, fishingEnabled: false, dropGamesEnabled: false, activeDropGames: [], activeRaffles: [] });
    if (url.includes('/api/v1/admin/action-resources/counters'))
      return json([{ id: 'c1', counterName: 'wins' }, { id: 'c2', counterName: 'losses' }]);
    return json({}, 404);
  });
}

function findCall(spy: ReturnType<typeof mockFetch>, method: string, fragment: string) {
  return spy.mock.calls.find(([input, init]) => String(input).includes(fragment) && (init?.method ?? 'GET') === method);
}

function bodyOf(call: ReturnType<typeof findCall>) {
  return JSON.parse(String(call?.[1]?.body ?? '{}'));
}

afterEach(() => {
  vi.restoreAllMocks();
  hubHandlers.clear();
  notifications.clean();
  notifications.cleanQueue();
});

describe('HomePage', () => {
  it('shows public widgets to viewers without streamer controls', async () => {
    mockFetch({ roles: [] });
    renderWithProviders(<HomePage />);

    expect(await screen.findByText('Boss Rush')).toBeInTheDocument();
    expect(await screen.findByText('Up Next')).toBeInTheDocument();
    expect(await screen.findByText('Song B')).toBeInTheDocument();
    expect(screen.queryByText('Song C')).not.toBeInTheDocument();
    expect(await screen.findByText('Deaths')).toBeInTheDocument();
    expect(screen.getByText('Elden Ring')).toBeInTheDocument();
    expect(await screen.findByText('Steam Gift Card')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Sign In to Claim Bonus' })).toHaveAttribute('href', '/signin?r=%2F');
    expect(screen.queryByText('Streamer Tools')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit Homepage Layout' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Increment/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Add .* to cooldown/ })).not.toBeInTheDocument();
  });

  it('hides feature-gated widgets when their features are off', async () => {
    mockFetch({
      roles: [],
      features: { BonusTickets: false, GiveawayFeature: false, Fishing: false, DropGames: false },
    });
    renderWithProviders(<HomePage />);

    expect(await screen.findByText('Boss Rush')).toBeInTheDocument();
    expect(screen.queryByText('Current Giveaway')).not.toBeInTheDocument();
    expect(screen.queryByText('Live Stream Games')).not.toBeInTheDocument();
  });

  it('offers retry when the layout fails to load', async () => {
    let fail = true;
    mockFetch({ layoutResponse: () => (fail ? json({ title: 'Boom', detail: 'Layout broke' }, 500) : json(layout())) });
    renderWithProviders(<HomePage />);

    expect(await screen.findByText('Layout broke')).toBeInTheDocument();
    fail = false;
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByText('Boss Rush')).toBeInTheDocument();
  });

  it('lets the streamer adjust counters and applies live hub updates', async () => {
    const spy = mockFetch({
      handler: (url) => (url.includes('/api/v1/homepage/counters/adjust') ? json({ value: 4, currentGame: '' }) : undefined),
    });
    renderWithProviders(<HomePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Increment Wins' }));
    await waitFor(() => expect(screen.getByText('4')).toBeInTheDocument());
    expect(bodyOf(findCall(spy, 'POST', '/api/v1/homepage/counters/adjust'))).toEqual({
      counterType: 'generic',
      counterName: 'wins',
      operation: 'increment',
    });

    act(() => hubHandlers.get('CounterUpdated')?.({ counterName: 'WINS', amount: 9 }));
    expect(await screen.findByText('9')).toBeInTheDocument();

    act(() => hubHandlers.get('DeathCounterUpdated')?.({ game: 'Hollow Knight', amount: 30 }));
    expect(await screen.findByText('30')).toBeInTheDocument();
    expect(screen.getByText('Hollow Knight')).toBeInTheDocument();
  });

  it('runs streamer tools and sends chat messages', async () => {
    const spy = mockFetch({
      handler: (url) =>
        url.includes('/api/v1/homepage/tools/') || url.includes('/api/v1/homepage/send-message')
          ? Promise.resolve(new Response(null, { status: 204 }))
          : undefined,
    });
    renderWithProviders(<HomePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Pause Alerts' }));
    await waitFor(() => expect(findCall(spy, 'POST', '/api/v1/homepage/tools/pause-alerts')).toBeTruthy());

    fireEvent.click(screen.getAllByLabelText('Send As', { selector: 'input' })[0]);
    fireEvent.click(await screen.findByText('Bot', { selector: '[role="option"] span' }));
    fireEvent.click(await screen.findByLabelText('Source Only (Own Channel / Stream Together)'));
    fireEvent.change(screen.getByLabelText('Message'), { target: { value: 'hello chat' } });
    fireEvent.click(screen.getByRole('button', { name: 'Send' }));

    await waitFor(() =>
      expect(bodyOf(findCall(spy, 'POST', '/api/v1/homepage/send-message'))).toEqual({
        message: 'hello chat',
        sendAs: 'bot',
        sourceOnly: true,
      })
    );
    await waitFor(() => expect(screen.getByLabelText('Message')).toHaveValue(''));
  });

  it('edits and saves the layout with the loaded revision', async () => {
    const spy = mockFetch({
      handler: (url, init) =>
        url.endsWith('/api/v1/homepage/layout') && init?.method === 'PUT'
          ? json(layout('rev-2', JSON.parse(String(init.body)).widgets))
          : undefined,
    });
    renderWithProviders(<HomePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Homepage Layout' }));
    const editor = (await screen.findByText('Homepage Layout')).closest('.mantine-Card-root') as HTMLElement;

    fireEvent.click(within(editor).getByRole('button', { name: 'Remove Stream Schedule' }));
    fireEvent.click(within(editor).getByRole('button', { name: 'Add Widget' }));
    const titles = within(editor).getAllByLabelText('Title');
    fireEvent.change(titles[titles.length - 1], { target: { value: 'Queue' } });
    fireEvent.click(within(editor).getAllByRole('button', { name: 'Move up' })[1]);

    fireEvent.click(within(editor).getByRole('button', { name: 'Save Layout' }));

    await waitFor(() => expect(findCall(spy, 'PUT', '/api/v1/homepage/layout')).toBeTruthy());
    const body = bodyOf(findCall(spy, 'PUT', '/api/v1/homepage/layout'));
    expect(body.expectedRevision).toBe('rev-1');
    expect(body.widgets.map((w: { type: string }) => w.type)).toEqual([
      'song-requests',
      'streamer-tools',
      'counters',
      'giveaway',
      'live-games',
      'song-requests',
    ]);
    expect(body.widgets[5]).toMatchObject({ title: 'Queue', songLimit: 5 });
    expect(await screen.findByText('Homepage layout saved.')).toBeInTheDocument();
  });

  it('adds counters to a counters widget from the counter list', async () => {
    const spy = mockFetch({
      handler: (url, init) =>
        url.endsWith('/api/v1/homepage/layout') && init?.method === 'PUT' ? json(layout('rev-2')) : undefined,
    });
    renderWithProviders(<HomePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Homepage Layout' }));
    const editor = (await screen.findByText('Homepage Layout')).closest('.mantine-Card-root') as HTMLElement;
    fireEvent.click(within(editor).getByRole('button', { name: 'Add Counter' }));
    const counterSelects = within(editor).getAllByLabelText('Counter', { selector: 'input' });
    const newCounter = counterSelects[counterSelects.length - 1];
    fireEvent.change(newCounter, { target: { value: 'loss' } });
    const options = await screen.findAllByRole('option', { name: 'losses', hidden: true });
    fireEvent.click(options[options.length - 1]);
    fireEvent.click(within(editor).getByRole('button', { name: 'Save Layout' }));

    await waitFor(() => expect(findCall(spy, 'PUT', '/api/v1/homepage/layout')).toBeTruthy());
    const countersWidget = bodyOf(findCall(spy, 'PUT', '/api/v1/homepage/layout')).widgets.find(
      (w: { type: string }) => w.type === 'counters'
    );
    expect(countersWidget.counters[2]).toEqual({ counterType: 'generic', counterName: 'losses', customLabel: null });
  });

  it('shows a conflict and reloads the latest layout before saving again', async () => {
    let revision = 'rev-1';
    mockFetch({
      layoutResponse: () => json(layout(revision)),
      handler: (url, init) =>
        url.endsWith('/api/v1/homepage/layout') && init?.method === 'PUT'
          ? json({ title: 'Layout changed', detail: 'Changed elsewhere', status: 409 }, 409)
          : undefined,
    });
    renderWithProviders(<HomePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Homepage Layout' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Save Layout' }));

    expect(await screen.findByText('Layout changed elsewhere')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save Layout' })).toBeDisabled();

    revision = 'rev-9';
    fireEvent.click(screen.getByRole('button', { name: 'Reload Layout' }));
    await waitFor(() => expect(screen.queryByText('Layout changed elsewhere')).not.toBeInTheDocument());
    expect(screen.getByRole('button', { name: 'Save Layout' })).toBeEnabled();
  });

  it('resets the layout after confirmation', async () => {
    const spy = mockFetch({
      handler: (url) => (url.includes('/api/v1/homepage/layout/reset') ? json(layout('default', [])) : undefined),
    });
    renderWithProviders(<HomePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit Homepage Layout' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Reset to Default' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Reset to Default' }));

    await waitFor(() => expect(bodyOf(findCall(spy, 'POST', '/api/v1/homepage/layout/reset'))).toEqual({ expectedRevision: 'rev-1' }));
    expect(await screen.findByText('This layout is empty. Add a widget to restore the homepage.')).toBeInTheDocument();
  });
});

describe('NotFoundPage', () => {
  it('names the missing path and links home', () => {
    renderWithProviders(<NotFoundPage />, '/no-such-page');

    expect(screen.getByText('/no-such-page')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Go to Home' })).toHaveAttribute('href', '/');
  });
});
