import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ChannelPointsPage } from './ChannelPointsPage';
import { VoicesPage } from './VoicesPage';

function renderWithProviders(ui: React.ReactElement) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter>{ui}</MemoryRouter>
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

function reward(overrides: Record<string, unknown>) {
  return {
    id: 'owned-1',
    title: 'Hydrate',
    cost: 500,
    prompt: 'Drink water',
    isEnabled: true,
    isPaused: false,
    isUserInputRequired: false,
    backgroundColor: '#9146FF',
    shouldRedemptionsSkipQueue: false,
    isMaxPerStreamEnabled: false,
    maxPerStream: null,
    isMaxPerUserPerStreamEnabled: false,
    maxPerUserPerStream: null,
    isGlobalCooldownEnabled: true,
    globalCooldownSeconds: 60,
    isOwned: true,
    ...overrides,
  };
}

function voicesState(overrides: Record<string, unknown> = {}) {
  return {
    ttsEnabled: true,
    kokoroThreads: 2,
    maxKokoroThreads: 8,
    registeredVoices: [],
    userVoices: [],
    google: { configured: true, voiceCount: 0, refreshedUtc: null },
    piperCachedModels: [],
    pronunciations: [],
    ...overrides,
  };
}

function noContent() {
  return Promise.resolve(new Response(null, { status: 204 }));
}

describe('CP-3.7 Settings pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    window.localStorage.clear();
  });

  it('ChannelPointsPage edits owned rewards and shows external rewards read-only', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/channel-points/owned-1') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/api/v1/channel-points')) {
        return json([reward({}), reward({ id: 'ext-1', title: 'Highlight', isOwned: false, isPaused: true })]);
      }
      return undefined;
    });

    renderWithProviders(<ChannelPointsPage />);

    expect(await screen.findByText('Hydrate')).toBeInTheDocument();
    expect(screen.getAllByText('1m cooldown')).toHaveLength(2);
    expect(screen.getByRole('button', { name: 'Delete Hydrate' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Delete Highlight' })).not.toBeInTheDocument();
    expect(screen.getByLabelText('Pause Highlight')).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: 'View Highlight' }));
    expect(await screen.findByText(/can only be changed from the Twitch dashboard/)).toBeInTheDocument();
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' });

    fireEvent.click(screen.getByRole('button', { name: 'Edit Hydrate' }));
    const dialog = await screen.findByRole('dialog', { name: /Edit Reward/ });
    const nameInput = within(dialog).getByLabelText(/^Name/);
    expect(nameInput).toHaveValue('Hydrate');
    expect(within(dialog).getByLabelText('Cooldown minutes')).toHaveValue('1');
    fireEvent.change(nameInput, { target: { value: 'Hydrate Now' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save Changes' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([, i]) => i?.method === 'PUT');
      const body = JSON.parse(String(call![1]!.body));
      expect(body.title).toBe('Hydrate Now');
      expect(body.globalCooldownSeconds).toBe(60);
    });
  });

  it('ChannelPointsPage explains why a new reward cannot be created yet', async () => {
    const fetchSpy = mockFetch((url) => {
      if (url.endsWith('/api/v1/channel-points')) return json([]);
      return undefined;
    });

    renderWithProviders(<ChannelPointsPage />);

    expect(await screen.findByText('No rewards found. Create one to get started.')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Create Reward' }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('A reward name is required.')).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Create Reward' })).toBeDisabled();

    fireEvent.change(within(dialog).getByLabelText(/^Name/), { target: { value: 'Stretch' } });
    fireEvent.click(within(dialog).getByLabelText('Cooldown between redemptions'));
    expect(within(dialog).getByRole('button', { name: 'Create Reward' })).toBeEnabled();
    expect(fetchSpy.mock.calls.some(([, i]) => i?.method === 'POST')).toBe(false);
  });

  it('ChannelPointsPage pauses a reward inline with the full payload', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/channel-points/owned-1') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/api/v1/channel-points')) return json([reward({})]);
      return undefined;
    });

    renderWithProviders(<ChannelPointsPage />);

    fireEvent.click(await screen.findByLabelText('Pause Hydrate'));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([, i]) => i?.method === 'PUT');
      expect(JSON.parse(String(call![1]!.body))).toMatchObject({ title: 'Hydrate', cost: 500, isPaused: true, isGlobalCooldownEnabled: true });
    });
  });

  it('ChannelPointsPage remembers the chosen layout', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/channel-points')) return json([reward({})]);
      return undefined;
    });

    renderWithProviders(<ChannelPointsPage />);

    await screen.findByText('Hydrate');
    expect(screen.queryByRole('columnheader', { name: 'Limits' })).not.toBeInTheDocument();
    fireEvent.click(screen.getByLabelText('List'));

    expect(await screen.findByRole('columnheader', { name: 'Limits' })).toBeInTheDocument();
    expect(window.localStorage.getItem('ptb-channel-points-view')).toBe('"list"');
  });

  it('VoicesPage shows the pool and viewer voices with warnings', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/voices')) {
        return json(voicesState({
          ttsEnabled: false,
          google: { configured: false, voiceCount: 0, refreshedUtc: null },
          registeredVoices: [{ id: 'v1', type: 'Kokoro', name: 'af_heart', languageCode: 'en-US', sex: 'Female' }],
          userVoices: [
            { id: 'u1', username: 'viewer1', type: 'Piper', name: 'en_US-lessac-medium', languageCode: 'en-US', sex: 'Male' },
            { id: 'u2', username: 'viewer2', type: 'Google', name: 'en-US-Neural2-A', languageCode: 'en-US', sex: 'Male' },
          ],
        }));
      }
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    expect(await screen.findByText('Text-to-Speech is disabled')).toBeInTheDocument();
    expect(screen.getByText('Google voices are in use without credentials')).toBeInTheDocument();
    expect(screen.getByText('viewer1')).toBeInTheDocument();
    expect(screen.getByText('af_heart')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Preview en-US-Neural2-A' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Preview af_heart' })).toBeEnabled();
  });

  it('VoicesPage previews a voice with a custom sentence', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/voices/preview') && init?.method === 'POST') return json({ url: '/tts/preview.wav' });
      if (url.endsWith('/api/v1/voices')) {
        return json(voicesState({ registeredVoices: [{ id: 'v1', type: 'Kokoro', name: 'af_heart', languageCode: 'en-US', sex: 'Female' }] }));
      }
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    fireEvent.change(await screen.findByLabelText('Custom preview sentence'), { target: { value: 'Hello chat' } });
    fireEvent.click(await screen.findByRole('button', { name: 'Preview af_heart' }));

    expect(await screen.findByRole('button', { name: 'Close preview' })).toBeInTheDocument();
    const call = fetchSpy.mock.calls.find(([u]) => String(u).endsWith('/voices/preview'));
    expect(JSON.parse(String(call![1]!.body))).toMatchObject({ type: 'Kokoro', name: 'af_heart', text: 'Hello chat' });
  });

  it('VoicesPage assigns a library voice to a viewer from the engine panel', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/voices/users') && init?.method === 'POST') return noContent();
      if (url.endsWith('/api/v1/voices/library/kokoro')) return json([{ type: 'Kokoro', name: 'am_adam', languageCode: 'en-US', sex: 'Male' }]);
      if (url.endsWith('/api/v1/voices/library/piper')) return json([]);
      if (url.endsWith('/api/v1/voices/library/google')) return json({ configured: true, refreshedUtc: null, voices: [] });
      if (url.endsWith('/api/v1/voices')) {
        return json(voicesState({ userVoices: [{ id: 'u1', username: 'viewer2', type: 'Kokoro', name: 'af_heart', languageCode: 'en-US', sex: 'Female' }] }));
      }
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'Engines' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Kokoro engine' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Assign am_adam to a viewer' }));

    const dialog = await screen.findByRole('dialog', { name: 'Assign Viewer Voice' });
    fireEvent.change(within(dialog).getByLabelText(/^Viewer/), { target: { value: 'Viewer2' } });
    expect(within(dialog).getByText('Current voices:')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Assign Voice' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([u, i]) => String(u).endsWith('/voices/users') && i?.method === 'POST');
      expect(JSON.parse(String(call![1]!.body))).toEqual({
        username: 'Viewer2',
        voice: { type: 'Kokoro', name: 'am_adam', languageCode: 'en-US', sex: 'Male' },
      });
    });
  });

  it('VoicesPage adds a pronunciation to the existing list', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/voices/settings/pronunciations') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/api/v1/voices')) return json(voicesState({ pronunciations: [{ word: 'gg', spokenAs: 'good game' }] }));
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'Pronunciations' }));
    expect(await screen.findByText('good game')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Word or name'), { target: { value: '@bu11etman' } });
    fireEvent.change(screen.getByLabelText('Say it as'), { target: { value: 'bulletman' } });
    fireEvent.click(screen.getByRole('button', { name: 'Add' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([u, i]) => String(u).endsWith('/voices/settings/pronunciations') && i?.method === 'PUT');
      expect(JSON.parse(String(call![1]!.body))).toEqual({
        pronunciations: [
          { word: 'gg', spokenAs: 'good game' },
          { word: 'bu11etman', spokenAs: 'bulletman' },
        ],
      });
    });
  });

  it('VoicesPage deletes a downloaded Piper model after warning that it is in use', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.includes('/api/v1/voices/piper/models/') && init?.method === 'DELETE') return noContent();
      if (url.endsWith('/api/v1/voices/library/piper')) {
        return json([{ type: 'Piper', name: 'en_US-lessac-medium', languageCode: 'en-US', sex: 'Male', isCompatible: true, isDownloaded: true }]);
      }
      if (url.endsWith('/api/v1/voices')) {
        return json(voicesState({
          piperCachedModels: [{ key: 'en_US-lessac-medium', sizeBytes: 63 * 1024 * 1024 }],
          registeredVoices: [{ id: 'v1', type: 'Piper', name: 'en_US-lessac-medium', languageCode: 'en-US', sex: 'Male' }],
          userVoices: [{ id: 'u1', username: 'viewer1', type: 'Piper', name: 'en_US-lessac-medium', languageCode: 'en-US', sex: 'Male' }],
        }));
      }
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'Engines' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Delete model en_US-lessac-medium' }));

    const dialog = await screen.findByRole('dialog', { name: 'Delete Downloaded Model' });
    expect(within(dialog).getByText(/Used by the voice pool and 1 viewer/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([, i]) => i?.method === 'DELETE');
      expect(String(call![0])).toContain('/api/v1/voices/piper/models/en_US-lessac-medium');
    });
  });

  it('VoicesPage hides incompatible Piper voices and flags them where they are used', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/voices/library/piper')) {
        return json([
          { type: 'Piper', name: 'en_US-lessac-medium', languageCode: 'en-US', sex: 'None', isCompatible: true, isDownloaded: false },
          { type: 'Piper', name: 'de_DE-kerstin-medium', languageCode: 'de-DE', sex: 'None', isCompatible: false, isDownloaded: true },
        ]);
      }
      if (url.endsWith('/api/v1/voices')) {
        return json(voicesState({
          piperCachedModels: [{ key: 'de_DE-kerstin-medium', sizeBytes: 60 * 1024 * 1024 }],
          registeredVoices: [{ id: 'v1', type: 'Piper', name: 'de_DE-kerstin-medium', languageCode: 'de-DE', sex: 'None' }],
        }));
      }
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    expect(await screen.findByText('Some Piper voices in use cannot be spoken')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'Engines' }));
    expect(await screen.findByText('en_US-lessac-medium')).toBeInTheDocument();
    expect(screen.getByText('Incompatible')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Preview de_DE-kerstin-medium' })).not.toBeInTheDocument();

    fireEvent.click(screen.getByLabelText('Show incompatible (1)'));
    expect(await screen.findByRole('button', { name: 'Preview de_DE-kerstin-medium' })).toBeDisabled();
  });

  it('VoicesPage keeps the cached Google list when a refresh fails', async () => {
    mockFetch((url, init) => {
      if (url.endsWith('/api/v1/voices/library/google/refresh') && init?.method === 'POST') {
        return json({ title: 'Refresh failed', detail: 'Google did not return a voice list: timeout' }, 502);
      }
      if (url.endsWith('/api/v1/voices/library/google')) {
        return json({ configured: true, refreshedUtc: '2026-11-01T00:00:00Z', voices: [{ type: 'Google', name: 'en-US-Neural2-A', languageCode: 'en-US', sex: 'Male' }] });
      }
      if (url.endsWith('/api/v1/voices/library/piper')) return json([]);
      if (url.endsWith('/api/v1/voices')) return json(voicesState({ google: { configured: true, voiceCount: 1, refreshedUtc: '2026-11-01T00:00:00Z' } }));
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'Engines' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Google Cloud engine' }));
    expect(await screen.findByText('en-US-Neural2-A')).toBeInTheDocument();
    expect(screen.getByText('Neural2')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Refresh from Google' }));

    expect(await screen.findByText(/Google did not return a voice list: timeout/)).toBeInTheDocument();
    expect(screen.getByText('en-US-Neural2-A')).toBeInTheDocument();
  });

  it('VoicesPage disables Google actions when credentials are missing', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/voices/library/google')) {
        return json({ configured: false, refreshedUtc: null, voices: [{ type: 'Google', name: 'en-US-Neural2-A', languageCode: 'en-US', sex: 'Male' }] });
      }
      if (url.endsWith('/api/v1/voices/library/piper')) return json([]);
      if (url.endsWith('/api/v1/voices')) return json(voicesState({ google: { configured: false, voiceCount: 1, refreshedUtc: null } }));
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'Engines' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Google Cloud engine' }));

    expect(await screen.findByText('en-US-Neural2-A')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Refresh from Google' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Add en-US-Neural2-A to pool' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Assign en-US-Neural2-A to a viewer' })).toBeDisabled();
  });

  it('VoicesPage shows a Retry option when voices fail to load', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/voices')) return json({ title: 'Error', detail: 'Database unavailable' }, 500);
      return undefined;
    });

    renderWithProviders(<VoicesPage />);

    expect(await screen.findByText('Database unavailable')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });
});
