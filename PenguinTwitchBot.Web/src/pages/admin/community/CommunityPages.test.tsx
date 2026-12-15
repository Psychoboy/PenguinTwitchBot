import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AutoShoutoutsPage } from './AutoShoutoutsPage';
import { BlacklistPage } from './BlacklistPage';
import { RaidHistoryPage } from './RaidHistoryPage';

function renderAt(path: string, routePath: string, element: React.ReactElement) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter initialEntries={[path]}>
          <Routes>
            <Route path={routePath} element={element} />
            <Route path="*" element={element} />
          </Routes>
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

function raidRow(overrides: Record<string, unknown>) {
  return {
    id: 'r1',
    userId: '100',
    name: 'alpha',
    displayName: 'Alpha',
    totalIncomingRaids: 2,
    totalIncomingRaidViewers: 50,
    totalOutgoingRaids: 1,
    totalOutgoingRaidViewers: 10,
    isOnline: true,
    lastIncomingRaidUtc: '2026-11-01T00:00:00Z',
    lastOutgoingRaidUtc: null,
    lastGame: 'Space Game',
    isStreamTeamMember: false,
    streamTeamNames: [],
    isHistoryEntry: true,
    ...overrides,
  };
}

const wordFilter = {
  id: 'f1',
  phrase: 'badword',
  isRegex: false,
  permaBan: false,
  timeOutLength: 300,
  banReason: 'Using a blacklisted phrase',
  isSilent: false,
  message: 'Bad phrase used',
  excludeRegulars: true,
  excludeSubscribers: false,
  excludeVips: false,
};

describe('CP-3.7 Community pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('RaidHistoryPage filters to online creators by default and shows team badges', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/raid-history')) {
        return json({
          showLiveTeamMembers: false,
          items: [
            raidRow({ isStreamTeamMember: true, streamTeamNames: ['Penguins'] }),
            raidRow({ id: 'r2', userId: '200', name: 'bravo', displayName: 'Bravo', isOnline: false }),
          ],
        });
      }
      return undefined;
    });

    renderAt('/raidhistory', '/raidhistory', <RaidHistoryPage />);

    expect(await screen.findByRole('link', { name: 'Alpha' })).toHaveAttribute('href', 'https://twitch.tv/alpha');
    expect(screen.getByText('Team')).toBeInTheDocument();
    expect(screen.queryByText('Bravo')).not.toBeInTheDocument();
    expect(screen.getByText('1 creator(s)')).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText('Online only'));
    expect(await screen.findByText('Bravo')).toBeInTheDocument();
    expect(screen.getByText('2 creator(s)')).toBeInTheDocument();
    expect(screen.getAllByText('25').length).toBeGreaterThan(0);
  });

  it('RaidHistoryPage shows an error with Retry before any empty state', async () => {
    let calls = 0;
    mockFetch((url) => {
      if (url.endsWith('/api/v1/raid-history')) {
        calls += 1;
        return calls === 1 ? json({ title: 'Boom', detail: 'Server exploded' }, 500) : json({ showLiveTeamMembers: false, items: [] });
      }
      return undefined;
    });

    renderAt('/raidhistory', '/raidhistory', <RaidHistoryPage />);

    expect(await screen.findByText('Server exploded')).toBeInTheDocument();
    expect(screen.queryByText('No raid history available.')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByText('No raid history available.')).toBeInTheDocument();
  });

  it('RaidHistoryPage confirms before starting a raid', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/raid-history')) return json({ showLiveTeamMembers: false, items: [raidRow({})] });
      if (url.endsWith('/api/v1/raid-history/raid') && init?.method === 'POST') return Promise.resolve(new Response(null, { status: 204 }));
      return undefined;
    });

    renderAt('/raidhistory', '/raidhistory', <RaidHistoryPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Raid' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Raid' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([u]) => String(u).endsWith('/raid-history/raid'));
      expect(call?.[1]?.body).toBe(JSON.stringify({ name: 'alpha' }));
    });
  });

  it('RaidHistoryPage adds an auto shoutout and only allows raiding live channels', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/raid-history')) {
        return json({ showLiveTeamMembers: false, items: [raidRow({}), raidRow({ id: 'r2', userId: '200', name: 'bravo', displayName: 'Bravo', isOnline: false })] });
      }
      if (url.endsWith('/api/v1/auto-shoutouts') && init?.method === 'POST') {
        return json({ id: 's9', name: 'alpha', customMessage: null, autoPlayClip: false, useAi: true, additionalPrompt: '', lastShoutoutUtc: null }, 201);
      }
      if (url.endsWith('/api/v1/auto-shoutouts')) {
        return json([{ id: 's1', name: 'bravo', customMessage: null, autoPlayClip: false, useAi: true, additionalPrompt: '', lastShoutoutUtc: null }]);
      }
      return undefined;
    });

    renderAt('/raidhistory', '/raidhistory', <RaidHistoryPage />);

    await screen.findByRole('link', { name: 'Alpha' });
    fireEvent.click(screen.getByLabelText('Online only'));
    await screen.findByText('Bravo');

    const raidButtons = screen.getAllByRole('button', { name: 'Raid' });
    expect(raidButtons[0]).toBeEnabled();
    expect(raidButtons[1]).toBeDisabled();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Add auto shoutout for Bravo' })).toBeDisabled());

    fireEvent.click(screen.getByRole('button', { name: 'Add auto shoutout for Alpha' }));
    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([u, i]) => String(u).endsWith('/api/v1/auto-shoutouts') && i?.method === 'POST');
      expect(JSON.parse(String(call![1]!.body))).toMatchObject({ name: 'alpha', useAi: true });
    });
  });

  it('AutoShoutoutsPage summarizes shoutouts and creates one from the editor dialog', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/auto-shoutouts/team')) return json([]);
      if (url.endsWith('/api/v1/auto-shoutouts') && init?.method === 'POST') {
        return json({ id: 's2', name: 'newfriend', customMessage: null, autoPlayClip: false, useAi: true, additionalPrompt: '', lastShoutoutUtc: null }, 201);
      }
      if (url.endsWith('/api/v1/auto-shoutouts')) {
        return json([
          { id: 's1', name: 'buddy', customMessage: null, autoPlayClip: true, useAi: false, additionalPrompt: '', lastShoutoutUtc: null },
          { id: 's3', name: 'pal', customMessage: 'Go follow!', autoPlayClip: false, useAi: true, additionalPrompt: 'Mention their art', lastShoutoutUtc: null },
        ]);
      }
      return undefined;
    });

    renderAt('/community/auto-shoutouts', '/community/auto-shoutouts', <AutoShoutoutsPage />);

    expect(await screen.findByText('buddy')).toBeInTheDocument();
    expect(screen.getByText('Default message')).toBeInTheDocument();
    expect(screen.getByText('AI generated')).toBeInTheDocument();
    expect(screen.getByText('Extra prompt')).toBeInTheDocument();
    expect(screen.getByText('Fallback')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Add Team Members/ })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Add Shoutout' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Streamer Username/), { target: { value: '@NewFriend' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add Shoutout' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([u, i]) => String(u).endsWith('/api/v1/auto-shoutouts') && i?.method === 'POST');
      expect(call).toBeDefined();
      expect(JSON.parse(String(call![1]!.body)).name).toBe('@NewFriend');
    });
  });

  it('AutoShoutoutsPage blocks duplicate usernames before calling the API', async () => {
    const fetchSpy = mockFetch((url) => {
      if (url.endsWith('/api/v1/auto-shoutouts/team')) return json([]);
      if (url.endsWith('/api/v1/auto-shoutouts')) {
        return json([{ id: 's1', name: 'buddy', customMessage: 'Go follow!', autoPlayClip: false, useAi: true, additionalPrompt: '', lastShoutoutUtc: null }]);
      }
      return undefined;
    });

    renderAt('/community/auto-shoutouts', '/community/auto-shoutouts', <AutoShoutoutsPage />);

    await screen.findByText('buddy');
    fireEvent.click(screen.getByRole('button', { name: 'Add Shoutout' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Streamer Username/), { target: { value: 'Buddy' } });

    expect(await within(dialog).findByText("A shoutout for 'buddy' already exists.")).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Add Shoutout' })).toBeDisabled();
    expect(fetchSpy.mock.calls.some(([, i]) => i?.method === 'POST')).toBe(false);
  });

  it('AutoShoutoutsPage toggles AI inline with the full payload', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/auto-shoutouts/team')) return json([]);
      if (url.endsWith('/api/v1/auto-shoutouts/s1') && init?.method === 'PUT') {
        return json({ id: 's1', name: 'buddy', customMessage: 'Hi', autoPlayClip: true, useAi: true, additionalPrompt: '', lastShoutoutUtc: null });
      }
      if (url.endsWith('/api/v1/auto-shoutouts')) {
        return json([{ id: 's1', name: 'buddy', customMessage: 'Hi', autoPlayClip: true, useAi: false, additionalPrompt: '', lastShoutoutUtc: null }]);
      }
      return undefined;
    });

    renderAt('/community/auto-shoutouts', '/community/auto-shoutouts', <AutoShoutoutsPage />);

    fireEvent.click(await screen.findByLabelText('Use AI for buddy'));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([, i]) => i?.method === 'PUT');
      expect(JSON.parse(String(call![1]!.body))).toMatchObject({ name: 'buddy', customMessage: 'Hi', autoPlayClip: true, useAi: true });
    });
  });

  it('AutoShoutoutsPage edits shoutout settings and saves the full payload', async () => {
    const neon = {
      id: 'neon',
      name: 'Neon',
      style: 'neon',
      accentColor: '#9146ff',
      textColor: '',
      frameColor: '',
      cornerRadius: null,
      font: '',
      captionScale: 100,
      avatarSize: 150,
      gameArtSize: 100,
      avatarCorner: 'top-left',
      gameArtCorner: 'bottom-right',
      animation: 'fade',
      showAvatar: true,
      showGameArt: true,
      showCaption: true,
      showProgressBar: false,
      captionText: 'Checkout (name) and follow!',
      introMedia: '',
      introImageSeconds: 3,
      outroMedia: '',
      outroImageSeconds: 3,
      mediaVolume: 80,
      mediaFullScreen: false,
    };
    const settings = {
      cooldownHours: 12,
      sendChatMessage: true,
      sendTwitchShoutout: true,
      commandUsesAi: true,
      commandPlaysClip: true,
      defaultMessage: 'Follow (name)',
      unknownGameText: 'Something',
      clipSelection: 'featured',
      preferredClipAgeDays: 0,
      maxClipSeconds: 60,
      theme: 'neon',
      volume: 80,
      themes: null,
    };
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/auto-shoutouts/team')) return json([]);
      if (url.endsWith('/api/v1/auto-shoutouts/settings')) return json(init?.method === 'PUT' ? JSON.parse(String(init.body)) : { settings, builtInThemes: [neon] });
      if (url.endsWith('/api/v1/auto-shoutouts')) return json([]);
      return undefined;
    });

    renderAt('/community/auto-shoutouts', '/community/auto-shoutouts', <AutoShoutoutsPage />);

    fireEvent.click(await screen.findByRole('tab', { name: /Settings/ }));
    expect(await screen.findByTitle('Clip overlay preview')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Save Settings' })).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: 'Duplicate Theme' }));
    fireEvent.change(screen.getByLabelText(/Theme name/), { target: { value: 'Party' } });
    fireEvent.change(screen.getByLabelText('Intro media', { selector: 'input' }), { target: { value: '/media/intro.webm' } });
    fireEvent.click(screen.getByLabelText('Show progress bar'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Settings' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([, i]) => i?.method === 'PUT');
      const body = JSON.parse(String(call![1]!.body));
      expect(body).toMatchObject({ ...settings, themes: expect.any(Array) });
      expect(body.themes).toEqual([
        { ...neon, id: expect.stringMatching(/^[a-z0-9-]+$/), name: 'Party', introMedia: '/media/intro.webm', showProgressBar: true },
      ]);
    });
    await waitFor(() => expect(screen.getByRole('button', { name: 'Save Settings' })).toBeDisabled());
  });

  it('AutoShoutoutsPage bulk adds stream team members without a shoutout', async () => {
    const fetchSpy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/auto-shoutouts/team')) {
        return json([
          { userId: '1', login: 'buddy', displayName: 'Buddy', teamNames: ['Penguins'], isConfigured: true },
          { userId: '2', login: 'chilly', displayName: 'Chilly', teamNames: ['Penguins'], isConfigured: false },
          { userId: '3', login: 'frost', displayName: 'Frost', teamNames: ['Penguins'], isConfigured: false },
        ]);
      }
      if (url.endsWith('/api/v1/auto-shoutouts/bulk') && init?.method === 'POST') return json({ added: ['chilly', 'frost'], skipped: [] });
      if (url.endsWith('/api/v1/auto-shoutouts')) {
        return json([{ id: 's1', name: 'buddy', customMessage: null, autoPlayClip: false, useAi: true, additionalPrompt: '', lastShoutoutUtc: null }]);
      }
      return undefined;
    });

    renderAt('/community/auto-shoutouts', '/community/auto-shoutouts', <AutoShoutoutsPage />);

    fireEvent.click(await screen.findByRole('button', { name: /Add Team Members/ }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).queryByText('Buddy')).not.toBeInTheDocument();
    fireEvent.click(within(dialog).getByLabelText('Select all (2)'));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add 2 Streamers' }));

    await waitFor(() => {
      const call = fetchSpy.mock.calls.find(([u]) => String(u).endsWith('/auto-shoutouts/bulk'));
      expect(JSON.parse(String(call![1]!.body))).toMatchObject({ names: ['chilly', 'frost'] });
    });
  });

  it('BlacklistPage renders filters and tests a message against all rules', async () => {
    const fetchSpy = mockFetch((url) => {
      if (url.endsWith('/api/v1/blacklist/test')) return json({ matched: true, matches: [wordFilter], error: null });
      if (url.endsWith('/api/v1/blacklist')) return json([wordFilter]);
      return undefined;
    });

    renderAt('/blacklist', '/blacklist', <BlacklistPage />);

    expect(await screen.findByText('badword')).toBeInTheDocument();
    expect(screen.getByText('5m timeout')).toBeInTheDocument();
    expect(screen.getAllByText('Regulars').length).toBeGreaterThan(0);

    fireEvent.change(screen.getByLabelText('Sample Chat Message'), { target: { value: 'this has badword in it' } });

    expect(await screen.findByText('Caught by 1 filter(s)')).toBeInTheDocument();
    const call = fetchSpy.mock.calls.find(([u]) => String(u).endsWith('/blacklist/test'));
    expect(JSON.parse(String(call![1]!.body))).toEqual({ message: 'this has badword in it', pattern: null });
  });

  it('BlacklistPage opens the editor from the edit route and tests the draft pattern', async () => {
    const fetchSpy = mockFetch((url) => {
      if (url.endsWith('/api/v1/blacklist/test')) return json({ matched: false, matches: [], error: null });
      if (url.endsWith('/api/v1/blacklist/f1')) return json(wordFilter);
      if (url.endsWith('/api/v1/blacklist')) return json([wordFilter]);
      return undefined;
    });

    renderAt('/blacklist/f1', '/blacklist/:id', <BlacklistPage />);

    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('Edit Word Filter')).toBeInTheDocument();
    expect(within(dialog).getByLabelText(/Phrase \/ Pattern/)).toHaveValue('badword');

    fireEvent.change(within(dialog).getByLabelText('Try it'), { target: { value: 'all good here' } });
    expect(await within(dialog).findByText('No match.')).toBeInTheDocument();
    const call = fetchSpy.mock.calls.find(([u]) => String(u).endsWith('/blacklist/test'));
    expect(JSON.parse(String(call![1]!.body)).message).toBe('all good here');
    expect(JSON.parse(String(call![1]!.body)).pattern).toBeTruthy();
  });

  it('BlacklistPage requires a chat response unless the filter is silent', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/blacklist')) return json([]);
      return undefined;
    });

    renderAt('/blacklist', '/blacklist', <BlacklistPage />);

    expect(await screen.findByText('No word filters defined yet.')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Add Filter' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Phrase \/ Pattern/), { target: { value: 'spam' } });
    fireEvent.change(within(dialog).getByLabelText(/Chat Response Message/), { target: { value: '' } });

    expect(within(dialog).getByRole('button', { name: 'Add Filter' })).toBeDisabled();
    fireEvent.click(within(dialog).getByLabelText(/Silent/));
    expect(within(dialog).getByRole('button', { name: 'Add Filter' })).toBeEnabled();
  });

  it('BlacklistPage shows a not found message for a missing filter', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/blacklist/missing')) return json({ title: 'Not found', detail: 'That word filter no longer exists.' }, 404);
      return undefined;
    });

    renderAt('/blacklist/missing', '/blacklist/:id', <BlacklistPage />);

    expect(await screen.findByText('Word filter not found')).toBeInTheDocument();
  });
});
