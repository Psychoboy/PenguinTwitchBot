import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { GiveawayDrawPage } from '../giveaway/GiveawayDrawPage';
import { GiveawayExclusionsPage } from '../giveaway/GiveawayExclusionsPage';
import { WheelSpinPage } from '../wheel/WheelSpinPage';
import { FireworksQueuePage } from './FireworksQueuePage';
import { StreamTimerPage } from './StreamTimerPage';

function renderWithProviders(ui: React.ReactElement) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function bootstrapJson(roles = ['Streamer']) {
  return new Response(
    JSON.stringify({
      applicationTitle: 'Test Bot',
      streamOnline: true,
      twitchServiceStatus: 'Connected',
      sessionRevoked: false,
      currentVersion: '1.0.0',
      upgradeAvailable: false,
      supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
      user: { isAuthenticated: true, userId: 'u1', username: 'Streamer1', roles },
      features: {},
      themePreference: { themeId: 'default', isDarkMode: true },
    }),
    { status: 200, headers: { 'Content-Type': 'application/json' } }
  );
}

describe('CP-2.2 Overlays & Live Tools Pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders StreamTimerPage', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      return Promise.resolve(
        new Response(
          JSON.stringify({
            timerNames: ['Default', 'Break'],
            selected: { name: 'Default', isRunning: false, direction: 'down', currentSeconds: 300, formattedTime: '00:05:00' },
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<StreamTimerPage />);
    await waitFor(() => {
      expect(screen.getByText('Stream Timer')).toBeInTheDocument();
      expect(screen.getByText('00:05:00')).toBeInTheDocument();
    });
  });

  it('sends the chosen local time as a UTC countdown target', async () => {
    const timer = { name: 'Default', isRunning: false, direction: 'up', currentSeconds: 0, formattedTime: '00:00:00', targetUtc: null };
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      const body = url.includes('/count-down-to') ? timer : { timerNames: ['Default'], selected: timer };
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } }));
    });

    renderWithProviders(<StreamTimerPage />);
    fireEvent.change(await screen.findByLabelText('Date and time'), { target: { value: '2027-01-01T00:00' } });
    fireEvent.click(screen.getByRole('button', { name: 'Start countdown' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([input]) => String(input).includes('/timers/Default/count-down-to'));
      expect(JSON.parse(call?.[1]?.body as string)).toEqual({ target: new Date(2027, 0, 1).toISOString() });
    });
  });

  it('renders FireworksQueuePage', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      return Promise.resolve(
        new Response(
          JSON.stringify({
            globalMaxQueuedBursts: 100,
            standaloneUrl: '/fireworks.html?key=abc',
            queues: [
              {
                widgetId: '11111111-1111-1111-1111-111111111111',
                layoutName: 'Main Overlay',
                isEnabled: true,
                isConnected: true,
                pendingBursts: 5,
                maxQueuedBursts: 100,
                minLaunchGapMs: 250,
                rejectedBurstCount: 0,
                jobs: [],
              },
            ],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderWithProviders(<FireworksQueuePage />);
    await waitFor(() => {
      expect(screen.getByText('Fireworks Queue')).toBeInTheDocument();
      expect(screen.getByText('Main Overlay')).toBeInTheDocument();
    });
  });

  it('renders GiveawayDrawPage & GiveawayExclusionsPage', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      if (url.includes('/exclusions')) {
        return Promise.resolve(
          new Response(
            JSON.stringify([
              { id: 'e1', username: 'BotAccount', expireDateTimeUtc: null, reason: 'Bot', isMatched: true },
              { id: 'e2', username: 'oldname', expireDateTimeUtc: null, reason: null, isMatched: false },
            ]),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({ prize: 'Space Ship', imageUrl: null, pointTypeName: 'Tickets', pointsPerEntry: 69, entrantsCount: 2, entriesCount: 5, pastWinners: [] }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    const { unmount } = renderWithProviders(<GiveawayDrawPage />);
    await waitFor(() => {
      expect(screen.getByText('Draw Giveaway')).toBeInTheDocument();
      expect(screen.getByText('Space Ship')).toBeInTheDocument();
    });
    fireEvent.click(screen.getByRole('button', { name: 'Close & Refund' }));
    expect(await screen.findByText('69 Tickets')).toBeInTheDocument();
    unmount();

    renderWithProviders(<GiveawayExclusionsPage />);
    await waitFor(() => {
      expect(screen.getByText('Giveaway Exclusions')).toBeInTheDocument();
      expect(screen.getByText('BotAccount')).toBeInTheDocument();
    });
    expect(screen.getByText(/couldn't find a Twitch account for oldname/)).toBeInTheDocument();
    expect(screen.getAllByText('Not matched')).toHaveLength(1);
  });

  it('edits wheel slices and settings on WheelSpinPage', async () => {
    const settings = { spinSeconds: 10, soundEnabled: true, volume: 1, autoHide: false, autoHideSeconds: 5 };
    const slice = { weight: 1, enabled: true, backgroundColor: null, won: false };
    const wheel = {
      id: 'w1',
      name: 'Prize Wheel',
      winningMessage: 'Won {WheelSpinResult}',
      removeWinners: false,
      properties: [
        { ...slice, id: 's1', label: 'A' },
        { ...slice, id: 's2', label: 'B' },
      ],
    };
    const puts: { url: string; body: Record<string, unknown> }[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      let payload: unknown = { featureEnabled: true, overlayUrl: '/wheel.html?key=abc', settings, wheels: [wheel] };
      if (init?.method === 'PUT') {
        const body = JSON.parse(String(init.body));
        puts.push({ url, body });
        payload = url.endsWith('/settings') ? body : wheel;
      }
      return Promise.resolve(
        new Response(JSON.stringify(payload), { status: 200, headers: { 'Content-Type': 'application/json' } })
      );
    });

    renderWithProviders(<WheelSpinPage />);
    expect(await screen.findByDisplayValue('Prize Wheel')).toBeInTheDocument();
    expect(screen.getAllByText('50.0%')).toHaveLength(2);

    fireEvent.click(screen.getAllByLabelText('Enable slice')[0]);
    expect(screen.getByText('0.0%')).toBeInTheDocument();
    expect(screen.getByText('100.0%')).toBeInTheDocument();
    fireEvent.change(screen.getAllByLabelText('Slice color')[1], { target: { value: '#2ec4b6' } });
    fireEvent.click(screen.getByLabelText('Remove winners until reset'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Wheel' }));
    await waitFor(() => expect(puts).toHaveLength(1));
    expect(puts[0].body).toMatchObject({
      removeWinners: true,
      properties: [
        { id: 's1', enabled: false, backgroundColor: null },
        { id: 's2', enabled: true, backgroundColor: '#2ec4b6' },
      ],
    });

    fireEvent.click(screen.getByRole('tab', { name: 'Settings' }));
    fireEvent.click(await screen.findByLabelText('Auto-hide after result'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Settings' }));
    await waitFor(() => expect(puts).toHaveLength(2));
    expect(puts[1].body).toEqual({ ...settings, autoHide: true });
  });

  it('picks up a winner after a spin and leaves it out of the preview', async () => {
    const slice = { weight: 1, enabled: true, backgroundColor: null };
    let won = false;
    let preview: { properties: { label: string }[] } | null = null;
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      if (url.endsWith('/show-preview')) {
        preview = JSON.parse(String(init?.body));
        return Promise.resolve(new Response(null, { status: 204 }));
      }
      const state = {
        featureEnabled: true,
        overlayUrl: '/wheel.html?key=abc',
        settings: { spinSeconds: 10, soundEnabled: true, volume: 1, autoHide: false, autoHideSeconds: 5 },
        wheels: [
          {
            id: 'w1',
            name: 'Prize Wheel',
            winningMessage: 'Won',
            removeWinners: true,
            properties: [
              { ...slice, id: 's1', label: 'A', won },
              { ...slice, id: 's2', label: 'B', won: false },
            ],
          },
        ],
      };
      return Promise.resolve(
        new Response(JSON.stringify(state), { status: 200, headers: { 'Content-Type': 'application/json' } })
      );
    });

    renderWithProviders(<WheelSpinPage />);
    const reset = await screen.findByRole('button', { name: 'Reset Winners' });
    expect(reset).toBeDisabled();

    won = true;
    await waitFor(() => expect(reset).toBeEnabled(), { timeout: 4000 });
    expect(screen.getByText('0.0%')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Preview Draft' }));
    await waitFor(() => expect(preview?.properties.map((p) => p.label)).toEqual(['B']));
  });
});
