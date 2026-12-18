import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { joinButtonLabel, LiveGamesPage } from './LiveGamesPage';

describe('LiveGamesPage', () => {
  afterEach(() => {
    window.localStorage.clear();
    vi.restoreAllMocks();
  });

  it('renders fishing, active drop game, and active raffle cards', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: 'u1', username: 'Player1', roles: ['Viewer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/live-games/emotes')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              items: [{ name: 'penguinWave', url: 'https://cdn.example/wave.png' }],
              totalCount: 1,
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            anyInteractiveFeatureEnabled: true,
            fishingEnabled: true,
            dropGamesEnabled: true,
            fishingCooldown: { isOnCooldown: false, remainingSeconds: 0, isTournamentActive: false },
            activeDropGames: [
              {
                gameType: 'parachute',
                displayName: 'Parachute Drop',
                commandHint: '!drop',
                remainingSeconds: 45,
                totalEntries: 7,
                supportsEmoteInput: true,
                supportsPowerInput: false,
                userEntries: 0,
                maxEntriesPerUser: 1,
                canEnter: true,
                isClosed: false,
                closeRemainingSeconds: 0,
              },
            ],
            activeRaffles: [
              {
                raffleKey: 'bacon',
                raffleName: 'Bacon Raffle',
                totalAward: 500,
                pointTypeName: 'Pasties',
                winnerCount: 1,
                entryCount: 12,
                hasUserEntered: false,
                isCompleted: false,
                closeRemainingSeconds: 0,
                winners: [],
                userWon: false,
                eachAward: 0,
              },
            ],
            starship: null,
            fishingCanCast: true,
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter>
            <LiveGamesPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /cast line/i })).toBeInTheDocument();
      expect(screen.getByText('Parachute Drop')).toBeInTheDocument();
      expect(screen.getByText('Bacon Raffle')).toBeInTheDocument();
    });
    expect(screen.getByRole('link', { name: 'Tournaments' })).toHaveAttribute('href', '/fishing/tournaments');
    expect(screen.getByRole('link', { name: 'Inventory' })).toHaveAttribute('href', '/fishing/inventory');
    expect(screen.getByRole('button', { name: 'Join (!drop)' })).toBeInTheDocument();

    const emoteInput = screen.getByPlaceholderText('Search emote (optional)') as HTMLInputElement;
    fireEvent.change(emoteInput, { target: { value: 'penguinWave' } });
    expect(JSON.parse(window.localStorage.getItem('ptb_live_game_emotes') ?? '{}')).toEqual({
      parachute: 'penguinWave',
    });
  });

  it('restores saved emote selection from localStorage', async () => {
    window.localStorage.setItem('ptb_live_game_emotes', JSON.stringify({ parachute: 'penguinWave' }));

    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: 'u1', username: 'Player1', roles: ['Viewer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/live-games/emotes')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              items: [{ name: 'penguinWave', url: 'https://cdn.example/wave.png' }],
              totalCount: 1,
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            anyInteractiveFeatureEnabled: true,
            fishingEnabled: false,
            dropGamesEnabled: true,
            fishingCooldown: null,
            activeDropGames: [
              {
                gameType: 'parachute',
                displayName: 'Parachute Drop',
                commandHint: '!drop',
                remainingSeconds: 45,
                totalEntries: 2,
                supportsEmoteInput: true,
                supportsPowerInput: false,
                userEntries: 0,
                maxEntriesPerUser: 1,
                canEnter: true,
                isClosed: false,
                closeRemainingSeconds: 0,
              },
            ],
            activeRaffles: [],
            starship: null,
            fishingCanCast: false,
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter>
            <LiveGamesPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      const emoteInput = screen.getByPlaceholderText('Search emote (optional)') as HTMLInputElement;
      expect(emoteInput.value).toBe('penguinWave');
    });
  });

  it('sends the chosen platform when joining Platforms Roulette', async () => {
    const joinBodies: unknown[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      const json = (data: unknown) =>
        Promise.resolve(new Response(JSON.stringify(data), { status: 200, headers: { 'Content-Type': 'application/json' } }));
      if (url.includes('/api/v1/app/bootstrap')) {
        return json({
          applicationTitle: 'Test Bot',
          user: { isAuthenticated: true, userId: 'u1', username: 'Player1', roles: ['Viewer'] },
          features: {},
          supportLinks: {},
          themePreference: { themeId: 'default', isDarkMode: true },
        });
      }
      if (url.includes('/api/v1/live-games/emotes')) return json({ items: [], totalCount: 0 });
      if (url.includes('/drop-games/platform/join')) {
        joinBodies.push(JSON.parse(String(init?.body)));
        return json({ success: true, message: "You're in!" });
      }
      return json({
        anyInteractiveFeatureEnabled: true,
        fishingEnabled: false,
        dropGamesEnabled: true,
        fishingCooldown: null,
        activeDropGames: [
          {
            gameType: 'platform',
            displayName: 'Platforms Roulette',
            commandHint: '!platform',
            remainingSeconds: 45,
            totalEntries: 0,
            supportsEmoteInput: true,
            supportsPowerInput: false,
            userEntries: 0,
            maxEntriesPerUser: 1,
            canEnter: true,
            isClosed: false,
            closeRemainingSeconds: 0,
            choiceCount: 3,
          },
        ],
        activeRaffles: [],
        starship: null,
        fishingCanCast: false,
      });
    });

    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <MantineProvider>
          <MemoryRouter>
            <LiveGamesPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    const platformSelect = await screen.findByPlaceholderText('Random platform');
    await waitFor(() => expect(platformSelect).toBeEnabled());
    fireEvent.click(platformSelect);
    fireEvent.click(await screen.findByText('Platform 2'));
    fireEvent.click(screen.getByRole('button', { name: 'Join (!platform)' }));

    await waitFor(() => expect(joinBodies).toEqual([{ inputParam: null, choice: 2 }]));
  });

  it('labels the join button with the reason entry is blocked', () => {
    const golf = {
      gameType: 'golf',
      displayName: 'Golf',
      commandHint: '!golf',
      remainingSeconds: 30,
      totalEntries: 2,
      supportsEmoteInput: false,
      supportsPowerInput: true,
      userEntries: 1,
      maxEntriesPerUser: 3,
      canEnter: false,
      isClosed: false,
      closeRemainingSeconds: 0,
      choiceCount: 0,
    };
    expect(joinButtonLabel({ ...golf, entryBlockedReason: 'BallInMotion' })).toBe('Ball in motion...');
    expect(joinButtonLabel({ ...golf, entryBlockedReason: 'BallSunk' })).toBe('In the hole!');
    expect(joinButtonLabel({ ...golf, entryBlockedReason: 'LastCall' })).toBe('Last call passed');
    expect(joinButtonLabel({ ...golf, userEntries: 3, entryBlockedReason: 'EntryLimit' })).toBe('Done (3/3)');
    expect(joinButtonLabel({ ...golf, entryBlockedReason: null })).toBe('Closing...');
    expect(joinButtonLabel({ ...golf, canEnter: true })).toBe('Join (1/3)');
  });

  it('repairs all fishing gear from the fishing card', async () => {
    const repairCalls: string[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      const json = (data: unknown) =>
        Promise.resolve(new Response(JSON.stringify(data), { status: 200, headers: { 'Content-Type': 'application/json' } }));
      if (url.includes('/api/v1/app/bootstrap')) {
        return json({
          applicationTitle: 'Test Bot',
          streamOnline: true,
          twitchServiceStatus: 'Connected',
          sessionRevoked: false,
          currentVersion: '1.0.0',
          upgradeAvailable: false,
          supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
          user: { isAuthenticated: true, userId: 'u1', username: 'Player1', roles: ['Viewer'] },
          features: {},
          themePreference: { themeId: 'default', isDarkMode: true },
        });
      }
      if (url.includes('/api/v1/fishing/inventory/repair-all')) {
        repairCalls.push(String(init?.method));
        return json({ success: true, message: 'Repaired 2 items for 40 gold.', goldCharged: 40 });
      }
      return json({
        anyInteractiveFeatureEnabled: true,
        fishingEnabled: true,
        dropGamesEnabled: false,
        fishingCooldown: { isOnCooldown: false, remainingSeconds: 0, isTournamentActive: false },
        activeDropGames: [],
        activeRaffles: [],
        starship: null,
        fishingCanCast: true,
      });
    });

    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <MantineProvider>
          <Notifications />
          <MemoryRouter>
            <LiveGamesPage />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>
    );

    fireEvent.click(await screen.findByRole('button', { name: /Repair All/ }));
    await waitFor(() => expect(repairCalls).toEqual(['POST']));
    expect(await screen.findByText('Repaired 2 items for 40 gold.')).toBeInTheDocument();
  });
});
