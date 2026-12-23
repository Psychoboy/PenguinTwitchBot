import userEvent from '@testing-library/user-event';
import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { EmoteEffectsPage } from './EmoteEffectsPage';

const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } });

const bootstrap = {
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
};

const style = { count: 20, durationMs: 4000, size: 64, sizeVariance: 25, speed: 1, spin: 'off', wobble: false, pulse: false, fade: true, glow: false, rainbow: false, tilt: 0, randomness: 50, seasonal: true };

const state = {
  featureEnabled: true,
  hasWidget: false,
  overlayKey: 'key1',
  currentSeason: 'christmas',
  settings: {
    version: 1,
    passiveEnabled: true,
    passiveEffect: 'float',
    providers: ['twitch', 'bttv', 'ffz', '7tv'],
    blockedEmotes: [],
    ignoreKnownBots: true,
    passiveMinimumRank: 'viewer',
    countDuplicates: true,
    maxEmotesPerMessage: 5,
    passiveUserCooldownSeconds: 0,
    spawnBudgetPerSecond: 60,
    maxCountPerEffect: 100,
    maxSpellLength: 12,
    fallbackEmotes: [],
    fallbackRandomChannelEmotes: true,
    commandsRequireEmotes: false,
    replyWithUsage: true,
    splosionStyles: ['rain'],
    effects: { float: style, rain: style, cube: style, splosion: style },
    combo: { enabled: true, threshold: 5, windowSeconds: 10, showCounter: true, counterPosition: 'top-right', levelEffects: true, fireTrigger: true, levels: [{ count: 10, effect: 'explode' }] },
    seasonal: { mode: 'auto', customImage: '', chance: 100, scale: 100, offsetX: 0, offsetY: 0, ambient: false, dateOverrides: [] },
  },
  effects: [
    { kind: 'float', displayName: 'Float Up', commandName: 'emotefloatup', splosionChoice: true },
    { kind: 'rain', displayName: 'Rain', commandName: 'emoterain', splosionChoice: true },
    { kind: 'cube', displayName: 'Emote Cube', commandName: 'emotecube', splosionChoice: true },
    { kind: 'splosion', displayName: 'Emote Splosion', commandName: 'emotesplosion', splosionChoice: false },
  ],
};

function renderPage() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter>
          <EmoteEffectsPage />
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
}

describe('EmoteEffectsPage', () => {
  afterEach(() => vi.restoreAllMocks());

  it('loads settings, warns about a missing widget and saves edits', async () => {
    const saved: unknown[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(json(bootstrap));
      if (url.endsWith('/api/v1/admin/overlay/emote-effects') && init?.method === 'PUT') {
        saved.push(JSON.parse(String(init.body)));
        return Promise.resolve(json(state));
      }
      if (url.endsWith('/api/v1/admin/overlay/emote-effects')) return Promise.resolve(json(state));
      return Promise.resolve(json({}));
    });

    renderPage();

    expect(await screen.findByText(/No overlay layout has the Emote Effects widget yet/)).toBeTruthy();
    fireEvent.click(screen.getByRole('switch', { name: /Show emotes used in chat/ }));
    fireEvent.click(screen.getByRole('button', { name: /Save Settings/ }));

    await waitFor(() => expect(saved).toHaveLength(1));
    expect((saved[0] as { passiveEnabled: boolean }).passiveEnabled).toBe(false);
  });

  it('adds a seasonal date override', async () => {
    const saved: unknown[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(json(bootstrap));
      if (init?.method === 'PUT') saved.push(JSON.parse(String(init.body)));
      return Promise.resolve(json(state));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /Seasonal/ }));
    fireEvent.click(await screen.findByRole('button', { name: /Add date override/ }));
    fireEvent.click(screen.getByRole('button', { name: /Save Settings/ }));

    await waitFor(() => expect(saved).toHaveLength(1));
    const overrides = (saved[0] as { seasonal: { dateOverrides: { season: string }[] } }).seasonal.dateOverrides;
    expect(overrides).toHaveLength(1);
    expect(overrides[0].season).toBe('birthday');
  });

  it('accepts typed decimal speeds', async () => {
    const saved: unknown[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(json(bootstrap));
      if (init?.method === 'PUT') saved.push(JSON.parse(String(init.body)));
      return Promise.resolve(json(state));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /Effects/ }));
    fireEvent.click(await screen.findByRole('button', { name: /Float Up/ }));
    const speed = (await screen.findAllByLabelText('Speed'))[0] as HTMLInputElement;
    await waitFor(() => {
      speed.focus();
      expect(document.activeElement).toBe(speed);
    });
    await userEvent.clear(speed);
    await userEvent.type(speed, '2.5');
    expect(speed.value).toBe('2.5');
    fireEvent.click(screen.getByRole('button', { name: /Save Settings/ }));

    await waitFor(() => expect(saved).toHaveLength(1));
    expect((saved[0] as { effects: Record<string, { speed: number }> }).effects.float.speed).toBe(2.5);
  });

  it('picks the styles an Emote Splosion can use', async () => {
    const saved: unknown[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(json(bootstrap));
      if (init?.method === 'PUT') saved.push(JSON.parse(String(init.body)));
      return Promise.resolve(json(state));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /Effects/ }));
    fireEvent.click(await screen.findByRole('button', { name: /Emote Splosion/ }));
    const styles = await screen.findByLabelText('Splosion styles');
    expect(within(styles).queryByText('Emote Splosion')).toBeNull();
    fireEvent.click(within(styles).getByText('Emote Cube'));
    fireEvent.click(within(styles).getByText('Rain'));
    fireEvent.click(within(styles).getByText('Emote Cube'));
    fireEvent.click(within(styles).getByText('Emote Cube'));
    fireEvent.click(screen.getByRole('button', { name: /Save Settings/ }));

    await waitFor(() => expect(saved).toHaveLength(1));
    expect((saved[0] as { splosionStyles: string[] }).splosionStyles).toEqual(['cube']);
  });

  it('lists the chat commands', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(json(bootstrap));
      return Promise.resolve(json(state));
    });

    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: /Commands/ }));

    expect((await screen.findAllByText('!emoterain')).length).toBeGreaterThan(0);
    expect(screen.getByText('!emoteclear')).toBeTruthy();
  });
});
