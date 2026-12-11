import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { CreditsPage } from './CreditsPage';

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
}

function bootstrap() {
  return json({
    applicationTitle: 'Test Bot',
    streamOnline: true,
    twitchServiceStatus: 'Connected',
    sessionRevoked: false,
    currentVersion: '1.0.0',
    frontendBuildId: '',
    upgradeAvailable: false,
    supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
    user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles: ['Streamer'] },
    features: {},
    themePreference: { themeId: 'default', isDarkMode: true },
  });
}

const profile = { id: 'p1', name: 'Main', themeId: 't1', isDefault: true, config: { sections: [] } };
const theme = { id: 't1', name: 'Classic', description: null, isBuiltIn: true, config: { headerColor: '#123456' } };

function state() {
  return json({ overlayKey: 'key', retentionDays: 30, profiles: [profile], themes: [theme], sessions: [] });
}

function renderPage() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter>
          <CreditsPage />
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

describe('CreditsPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('shows a load error with Retry when the state request fails', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrap());
      if (url.includes('/credits/state')) return Promise.resolve(json({ title: 'Boom' }, 500));
      return Promise.resolve(json([]));
    });

    renderPage();
    expect(await screen.findByRole('button', { name: /retry/i })).toBeInTheDocument();
  });

  it('exports the theme document and imports theme JSON', async () => {
    const calls: { url: string; method: string; body: unknown }[] = [];
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      const method = init?.method ?? 'GET';
      if (method !== 'GET') calls.push({ url, method, body: init?.body ? JSON.parse(String(init.body)) : null });
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrap());
      if (url.includes('/credits/state')) return Promise.resolve(state());
      if (url.endsWith('/api/credits/export/theme/t1')) return Promise.resolve(json({ name: 'Classic', config: { headerColor: '#123456' } }));
      if (url.endsWith('/credits/themes/import') && method === 'POST') {
        return Promise.resolve(json({ ...theme, id: 't3', name: 'Shared', isBuiltIn: false }, 201));
      }
      return Promise.resolve(json([]));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /themes & styling/i }));
    const themesPanel = await screen.findByRole('tabpanel', { name: /themes & styling/i });
    fireEvent.click(within(themesPanel).getByRole('button', { name: /^export$/i }));
    await waitFor(() => expect(writeText).toHaveBeenCalledWith(expect.stringContaining('"headerColor": "#123456"')));

    fireEvent.click(within(themesPanel).getByRole('button', { name: /^import$/i }));
    fireEvent.change(await screen.findByLabelText('Theme JSON'), { target: { value: '{"name":"Shared"}' } });
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: /^import$/i }));

    await waitFor(() => expect(calls.some((c) => c.url.endsWith('/credits/themes/import'))).toBe(true));
    expect(calls.find((c) => c.url.endsWith('/credits/themes/import'))?.body).toEqual({ json: '{"name":"Shared"}' });
  });

  it('creates a new theme from the current styling and assigns it to the profile', async () => {
    const calls: { url: string; method: string; body: unknown }[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      const method = init?.method ?? 'GET';
      if (method !== 'GET') calls.push({ url, method, body: init?.body ? JSON.parse(String(init.body)) : null });
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrap());
      if (url.includes('/credits/state')) return Promise.resolve(state());
      if (url.endsWith('/credits/themes') && method === 'POST') {
        return Promise.resolve(json({ ...theme, id: 't2', name: 'Classic (Custom)', isBuiltIn: false }, 201));
      }
      if (url.includes('/credits/profiles/p1') && method === 'PUT') return Promise.resolve(json({ ...profile, themeId: 't2' }));
      return Promise.resolve(json([]));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /themes & styling/i }));
    fireEvent.click(await screen.findByRole('button', { name: /new theme/i }));
    expect(await screen.findByDisplayValue('Classic (Custom)')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /^create$/i }));

    await waitFor(() => expect(calls.some((c) => c.method === 'PUT')).toBe(true));
    const create = calls.find((c) => c.url.endsWith('/credits/themes'));
    expect(create?.body).toMatchObject({ name: 'Classic (Custom)', config: expect.objectContaining({ headerColor: '#123456' }) });
    const assign = calls.find((c) => c.method === 'PUT');
    expect(assign?.body).toMatchObject({ name: 'Main', themeId: 't2', config: { sections: [] } });
    expect(calls.some((c) => c.url.includes('/clone'))).toBe(false);
  });
  it('keeps the created theme and warns when assigning it fails', async () => {
    const posts: string[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      const method = init?.method ?? 'GET';
      if (method === 'POST') posts.push(url);
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrap());
      if (url.includes('/credits/state')) return Promise.resolve(state());
      if (url.endsWith('/credits/themes') && method === 'POST') {
        return Promise.resolve(json({ ...theme, id: 't2', name: 'Classic (Custom)', isBuiltIn: false }, 201));
      }
      if (url.includes('/credits/profiles/p1') && method === 'PUT') return Promise.resolve(json({ title: 'Boom' }, 500));
      return Promise.resolve(json([]));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /themes & styling/i }));
    fireEvent.click(await screen.findByRole('button', { name: /new theme/i }));
    fireEvent.click(await screen.findByRole('button', { name: /^create$/i }));

    expect(await screen.findByText('Theme Created, Not Assigned')).toBeInTheDocument();
    expect(posts.filter((u) => u.endsWith('/credits/themes'))).toHaveLength(1);
  });
});
