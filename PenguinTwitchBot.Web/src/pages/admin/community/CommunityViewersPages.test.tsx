import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { notifications } from '@mantine/notifications';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ConnectedViewersPage } from './ConnectedViewersPage';
import { KnownBotsPage } from './KnownBotsPage';
import { ManageQuotesPage } from './ManageQuotesPage';
import { SubscribersPage } from './SubscribersPage';
import { ViewerProfilePage } from './ViewerProfilePage';
import { ViewersPage } from './ViewersPage';

function renderAt(path: string, element: React.ReactElement) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter initialEntries={[path]}>
          <Routes>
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

function noContent() {
  return Promise.resolve(new Response(null, { status: 204 }));
}

function bootstrap(roles: string[]) {
  return json({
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
  });
}

type Handler = (url: string, init?: RequestInit) => Promise<Response> | undefined;

function mockFetch(handler: Handler, roles: string[] = ['Streamer']) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (url.includes('/api/v1/app/bootstrap')) return bootstrap(roles);
    return handler(url, init) ?? json({}, 404);
  });
}

function findCall(spy: ReturnType<typeof mockFetch>, predicate: (url: string, init?: RequestInit) => boolean) {
  return spy.mock.calls.find(([u, i]) => predicate(String(u), i as RequestInit | undefined));
}

const profile = {
  id: 'v1',
  userId: '42',
  username: 'alpha',
  displayName: 'Alpha',
  title: 'Chief',
  isBroadcaster: false,
  isModerator: true,
  isVip: false,
  isSubscriber: true,
  lastSeenUtc: '2026-12-01T00:00:00Z',
  followedUtc: '2025-01-01T00:00:00Z',
  accountCreatedUtc: '2020-01-01T00:00:00Z',
  messages: { value: 1234, rank: 3 },
  watchTimeSeconds: { value: 3600, rank: 5 },
  watchTime: '1 hour',
  points: [{ pointTypeId: 'p1', pointTypeName: 'Pasties', points: 500, rank: 2 }],
  subscription: {
    isActive: true,
    tier: '2000',
    isGift: false,
    gifterName: null,
    totalMonths: 10,
    consecutiveMonths: 4,
    lastSubUtc: '2026-11-01T00:00:00Z',
    endedAtUtc: null,
  },
  nameHistory: [] as unknown[],
};

function subscriber(overrides: Record<string, unknown> = {}) {
  return {
    id: 's1',
    userId: '1',
    username: 'alpha',
    displayName: 'Alpha',
    isActive: true,
    tier: '3000',
    isGift: true,
    gifterName: 'Santa',
    totalMonths: 12,
    consecutiveMonths: 3,
    lastSubUtc: '2026-11-01T00:00:00Z',
    endedAtUtc: null,
    viewerId: 'v1',
    ...overrides,
  };
}

const idleSync = { isRunning: false, canCancel: false, lastResult: null, lastError: null };

function subscribersPage(items: unknown[]) {
  return { items, totalCount: items.length, currentCount: 4, pastCount: 2, page: 1, pageSize: 25, sync: idleSync };
}

describe('CP-3.7B Community viewer pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    notifications.clean();
    notifications.cleanQueue();
  });

  it('KnownBotsPage validates input client-side and adds a normalized bot', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/known-bots') && init?.method === 'POST') return json({ id: 'b2', username: 'streamelements' }, 201);
      if (url.endsWith('/api/v1/known-bots')) return json([{ id: 'b1', username: 'nightbot' }]);
      return undefined;
    });

    renderAt('/community/known-bots', <KnownBotsPage />);

    expect(await screen.findByRole('link', { name: 'nightbot' })).toHaveAttribute('href', '/community/viewers/edit?name=nightbot');
    const input = screen.getByLabelText('Bot username');

    fireEvent.change(input, { target: { value: 'NightBot' } });
    expect(screen.getByText("'nightbot' is already a known bot.")).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Add Bot' })).toBeDisabled();

    fireEvent.change(input, { target: { value: 'bad name' } });
    expect(screen.getByText(/only contain letters, numbers, and underscores/)).toBeInTheDocument();

    fireEvent.change(input, { target: { value: '@StreamElements' } });
    fireEvent.click(screen.getByRole('button', { name: 'Add Bot' }));
    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/api/v1/known-bots') && i?.method === 'POST');
      expect(call?.[1]?.body).toBe(JSON.stringify({ username: 'streamelements' }));
    });
  });

  it('KnownBotsPage confirms before removing a bot', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/known-bots/b1') && init?.method === 'DELETE') return noContent();
      if (url.endsWith('/api/v1/known-bots')) return json([{ id: 'b1', username: 'nightbot' }]);
      return undefined;
    });

    renderAt('/community/known-bots', <KnownBotsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Remove nightbot' }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText(/no longer be excluded from viewer activity/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Remove' }));
    await waitFor(() => expect(findCall(spy, (u, i) => u.endsWith('/known-bots/b1') && i?.method === 'DELETE')).toBeDefined());
  });

  it('KnownBotsPage shows an error with Retry before any empty state', async () => {
    let calls = 0;
    mockFetch((url) => {
      if (url.endsWith('/api/v1/known-bots')) {
        calls += 1;
        return calls === 1 ? json({ title: 'Boom', detail: 'Bots exploded' }, 500) : json([]);
      }
      return undefined;
    });

    renderAt('/community/known-bots', <KnownBotsPage />);

    expect(await screen.findByText('Bots exploded')).toBeInTheDocument();
    expect(screen.queryByText('No known bots configured yet.')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByText('No known bots configured yet.')).toBeInTheDocument();
  });

  it('KnownBotsPage is restricted to Streamers and Moderators', async () => {
    mockFetch(() => undefined, ['Editor']);

    renderAt('/community/known-bots', <KnownBotsPage />);

    expect(await screen.findByText('Only Streamers and Moderators can access this page.')).toBeInTheDocument();
  });

  it('ConnectedViewersPage lists sessions and warns when revoking your own session', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/connected-viewers/revoke') && init?.method === 'POST') return noContent();
      if (url.endsWith('/api/v1/connected-viewers')) {
        return json({
          webSessions: [
            { sessionId: 'c1', username: 'Streamer1', userId: 'u1', lastPage: '/home', lastSeenUtc: '2026-12-01T00:00:00Z', ip: '1.1.1.1' },
            { sessionId: 'c2', username: '', userId: '', lastPage: '/', lastSeenUtc: '2026-12-01T00:00:00Z', ip: '2.2.2.2' },
          ],
          extensionSessions: [
            {
              sessionKey: 'e1',
              username: null,
              hasProfile: false,
              isIdentityShared: false,
              shortOpaqueId: 'abc123',
              role: 'viewer',
              lastFeature: 'fishing',
              firstSeenUtc: '2026-12-01T00:00:00Z',
              lastSeenUtc: '2026-12-01T00:00:00Z',
              ip: null,
              requestCount: 7,
            },
          ],
        });
      }
      return undefined;
    });

    renderAt('/community/connected-viewers', <ConnectedViewersPage />);

    expect(await screen.findByText('You')).toBeInTheDocument();
    expect(screen.getByText('/home')).toBeInTheDocument();
    expect(screen.getByText('(abc123)')).toBeInTheDocument();
    expect(screen.getByText('7 requests')).toBeInTheDocument();
    expect(screen.getByText('1.1.1.1')).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: /^Sign out/ })).toHaveLength(1);

    fireEvent.click(screen.getByRole('button', { name: 'Sign out Streamer1' }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText(/This is your own session/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Sign Out' }));
    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/connected-viewers/revoke') && i?.method === 'POST');
      expect(call?.[1]?.body).toBe(JSON.stringify({ userId: 'u1' }));
    });
  });

  it('ConnectedViewersPage hides IP addresses from Moderators', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/connected-viewers')) {
        return json({
          webSessions: [{ sessionId: 'c1', username: 'alpha', userId: 'u9', lastPage: '/home', lastSeenUtc: '2026-12-01T00:00:00Z', ip: null }],
          extensionSessions: [],
        });
      }
      return undefined;
    }, ['Moderator']);

    renderAt('/community/connected-viewers', <ConnectedViewersPage />);

    expect(await screen.findByText('alpha')).toBeInTheDocument();
    expect(screen.queryByRole('columnheader', { name: 'IP' })).not.toBeInTheDocument();
  });

  it('ViewerProfilePage hides the IP & Security tab from Moderators', async () => {
    const spy = mockFetch((url) => (url.endsWith('/api/v1/viewers/v1') ? json(profile) : undefined), ['Moderator']);

    renderAt('/community/viewers/edit?id=v1', <ViewerProfilePage />);

    expect(await screen.findByRole('tab', { name: 'Chat History' })).toBeInTheDocument();
    expect(screen.queryByRole('tab', { name: 'IP & Security' })).not.toBeInTheDocument();
    expect(findCall(spy, (u) => u.includes('/ip-logs'))).toBeUndefined();
  });

  it('ViewersPage requires 3 characters and shows search results with profile links', async () => {
    const spy = mockFetch((url) => {
      if (url.includes('/api/v1/viewers/search')) {
        return json({
          items: [
            { id: 'v1', username: 'alpha', displayName: 'Alpha', title: 'Chief', isSubscriber: true, isModerator: false, isVip: false, lastSeenUtc: null, matchedPreviousName: 'AlpOld' },
          ],
          truncated: true,
        });
      }
      if (url.endsWith('/api/v1/viewers/shared-ips')) return json([]);
      return undefined;
    });

    renderAt('/community/viewers', <ViewersPage />);

    const input = await screen.findByLabelText('Search viewers');
    fireEvent.change(input, { target: { value: 'al' } });
    expect(screen.getByText('Enter at least 3 characters.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Search' })).toBeDisabled();

    fireEvent.change(input, { target: { value: 'alp' } });
    fireEvent.click(screen.getByRole('button', { name: 'Search' }));

    expect(await screen.findByRole('link', { name: 'Alpha' })).toHaveAttribute('href', '/community/viewers/edit?name=alpha');
    expect(screen.getByText('Previously AlpOld')).toBeInTheDocument();
    expect(screen.getByText('Chief')).toBeInTheDocument();
    expect(screen.getByText('Subscriber')).toBeInTheDocument();
    expect(screen.getByText(/most recently seen matches/)).toBeInTheDocument();
    expect(findCall(spy, (u) => u.includes('/viewers/search?q=alp'))).toBeDefined();
  });

  it('ViewersPage shows shared IP accounts to Streamers and excludes a user from giveaways', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/viewers/shared-ips')) return json([{ user1: 'alpha', user2: 'bravo', user1Excluded: true, user2Excluded: false }]);
      if (url.endsWith('/api/v1/giveaway/admin/exclusions') && init?.method === 'POST') {
        return json({ id: 'x1', username: 'bravo', expireDateTimeUtc: null, reason: 'Shared IP account' }, 201);
      }
      return undefined;
    });

    renderAt('/community/viewers', <ViewersPage />);

    expect(await screen.findByText('Shared IP Accounts')).toBeInTheDocument();
    expect(await screen.findByText('Excluded')).toBeInTheDocument();
    expect(screen.getByText('Eligible')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Exclude alpha from giveaways' })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Exclude bravo from giveaways' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Exclude' }));
    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/giveaway/admin/exclusions') && i?.method === 'POST');
      expect(JSON.parse(String(call![1]!.body))).toMatchObject({ username: 'bravo' });
    });
  });

  const roleViewer = (id: string, name: string, roles: { mod?: boolean; vip?: boolean; sub?: boolean }, lastSeenUtc: string) => ({
    id,
    username: name,
    displayName: name,
    title: '',
    isModerator: roles.mod ?? false,
    isVip: roles.vip ?? false,
    isSubscriber: roles.sub ?? false,
    lastSeenUtc,
  });

  it('ViewersPage lists people with roles, filters old VIPs and removes VIP after confirming', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/viewers/roles')) {
        return json([
          roleViewer('v1', 'freshvip', { vip: true }, new Date().toISOString()),
          roleViewer('v2', 'oldvip', { vip: true }, '2024-01-01T00:00:00Z'),
          roleViewer('v3', 'somemod', { mod: true }, new Date().toISOString()),
        ]);
      }
      if (url.endsWith('/api/v1/viewers/v2/vip') && init?.method === 'DELETE') return noContent();
      return undefined;
    });

    renderAt('/community/viewers', <ViewersPage />);

    expect(await screen.findByText('somemod')).toBeInTheDocument();
    fireEvent.click(screen.getByText('VIPs (2)'));
    expect(screen.queryByText('somemod')).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Last seen filter'), { target: { value: '365' } });
    await waitFor(() => expect(screen.queryByText('freshvip')).not.toBeInTheDocument());

    fireEvent.click(screen.getByRole('button', { name: 'Remove VIP' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Remove VIP' }));
    await waitFor(() =>
      expect(findCall(spy, (u, i) => u.endsWith('/viewers/v2/vip') && i?.method === 'DELETE')).toBeDefined(),
    );
  });

  it('ViewersPage hides Remove VIP from Moderators who are not Editors', async () => {
    mockFetch((url) =>
      url.endsWith('/api/v1/viewers/roles')
        ? json([roleViewer('v1', 'avip', { vip: true }, new Date().toISOString())])
        : undefined,
    ['Moderator']);

    renderAt('/community/viewers', <ViewersPage />);

    expect(await screen.findByText('avip')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Remove VIP' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Update Roles' })).not.toBeInTheDocument();
  });

  it('ViewersPage updates roles from Twitch and reloads the list', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/viewers/roles/update') && init?.method === 'POST') return noContent();
      if (url.endsWith('/api/v1/viewers/roles')) return json([roleViewer('v1', 'avip', { vip: true }, new Date().toISOString())]);
      return undefined;
    });

    renderAt('/community/viewers', <ViewersPage />);

    expect(await screen.findByText('avip')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Update Roles' }));
    await waitFor(() =>
      expect(findCall(spy, (u, i) => u.endsWith('/viewers/roles/update') && i?.method === 'POST')).toBeDefined(),
    );
    await waitFor(() => expect(spy.mock.calls.filter(([u]) => String(u).endsWith('/api/v1/viewers/roles')).length).toBe(2));
  });

  it('ViewersPage hides shared IP accounts from Moderators who are not Editors', async () => {
    const spy = mockFetch(() => undefined, ['Moderator']);

    renderAt('/community/viewers', <ViewersPage />);

    expect(await screen.findByLabelText('Search viewers')).toBeInTheDocument();
    expect(screen.queryByText('Shared IP Accounts')).not.toBeInTheDocument();
    expect(findCall(spy, (u) => u.includes('/shared-ips'))).toBeUndefined();
  });

  it('ViewerProfilePage renders the profile by name and saves a new title', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/viewers/v1/title') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/api/v1/viewers/by-name/alpha')) return json(profile);
      return undefined;
    });

    renderAt('/community/viewers/edit?name=alpha', <ViewerProfilePage />);

    expect(await screen.findByRole('heading', { name: 'Alpha' })).toBeInTheDocument();
    expect(screen.getByText('Moderator')).toBeInTheDocument();
    expect(screen.getByText('1,234')).toBeInTheDocument();
    expect(screen.getByText('Pasties')).toBeInTheDocument();
    expect(screen.getByText(/10 months total, 4 consecutive, Tier 2/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Twitch/ })).toHaveAttribute('href', 'https://twitch.tv/alpha');

    const titleInput = screen.getByLabelText('Title');
    expect(screen.getByRole('button', { name: 'Save Title' })).toBeDisabled();
    fireEvent.change(titleInput, { target: { value: '  Captain ' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Title' }));
    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/viewers/v1/title') && i?.method === 'PUT');
      expect(call?.[1]?.body).toBe(JSON.stringify({ title: 'Captain' }));
    });
  });

  it('ViewerProfilePage shows an empty name history', async () => {
    mockFetch((url) => (url.endsWith('/api/v1/viewers/by-name/alpha') ? json(profile) : undefined));

    renderAt('/community/viewers/edit?name=alpha', <ViewerProfilePage />);

    expect(await screen.findByText('No name changes recorded.')).toBeInTheDocument();
  });

  it('ViewerProfilePage lists name changes and hides unchanged usernames', async () => {
    const nameHistory = [
      { id: 'n2', oldUsername: 'alpha', newUsername: 'alpha', oldDisplayName: 'aLPHa', newDisplayName: 'Alpha', changedUtc: '2026-12-02T00:00:00Z' },
      { id: 'n1', oldUsername: 'beta', newUsername: 'alpha', oldDisplayName: 'Beta', newDisplayName: 'aLPHa', changedUtc: '2026-12-01T00:00:00Z' },
    ];
    mockFetch((url) => (url.endsWith('/api/v1/viewers/by-name/alpha') ? json({ ...profile, nameHistory }) : undefined));

    renderAt('/community/viewers/edit?name=alpha', <ViewerProfilePage />);

    const rows = within((await screen.findByText('@beta')).closest('table')!).getAllByRole('row');
    expect(rows[1]).toHaveTextContent('aLPHaAlpha');
    expect(rows[1]).not.toHaveTextContent('@');
    expect(rows[2]).toHaveTextContent('Beta@betaaLPHa@alpha');
  });

  it('ViewerProfilePage signs a viewer out everywhere after confirming', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/connected-viewers/revoke') && init?.method === 'POST') return noContent();
      if (url.endsWith('/api/v1/viewers/v1')) return json(profile);
      return undefined;
    });

    renderAt('/community/viewers/edit?id=v1', <ViewerProfilePage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Sign Out Everywhere' }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('Sign out Alpha on every device? They will have to sign in again.')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Sign Out' }));

    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/connected-viewers/revoke') && i?.method === 'POST');
      expect(call?.[1]?.body).toBe(JSON.stringify({ userId: '42' }));
    });
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('ViewerProfilePage hides Sign Out Everywhere on the broadcaster profile from Moderators', async () => {
    mockFetch((url) => (url.endsWith('/api/v1/viewers/v1') ? json({ ...profile, isBroadcaster: true }) : undefined), ['Moderator']);

    renderAt('/community/viewers/edit?id=v1', <ViewerProfilePage />);

    expect(await screen.findByRole('heading', { name: 'Alpha' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Sign Out Everywhere' })).not.toBeInTheDocument();
  });

  it('ViewerProfilePage shows a not found alert for unknown viewers', async () => {
    mockFetch((url) => {
      if (url.includes('/api/v1/viewers/by-name/')) return json({ title: 'Not found', detail: 'That viewer could not be found.' }, 404);
      return undefined;
    });

    renderAt('/community/viewers/edit?name=ghost', <ViewerProfilePage />);

    expect(await screen.findByText('Viewer not found')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Retry' })).not.toBeInTheDocument();
  });

  it('ViewerProfilePage pages chat history and can include bot commands', async () => {
    const spy = mockFetch((url) => {
      if (url.endsWith('/api/v1/viewers/v1')) return json(profile);
      if (url.includes('/api/v1/viewers/v1/chat')) {
        const include = url.includes('includeCommands=true');
        return json({
          items: [{ id: 'm1', message: include ? '!fish' : 'hello chat', createdUtc: '2026-12-01T00:00:00Z' }],
          totalCount: 1,
          page: 1,
          pageSize: 25,
        });
      }
      return undefined;
    });

    renderAt('/community/viewers/edit?id=v1', <ViewerProfilePage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'Chat History' }));
    expect(await screen.findByText('hello chat')).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText('Include Bot Commands'));
    expect(await screen.findByText('!fish')).toBeInTheDocument();
    expect(findCall(spy, (u) => u.includes('/viewers/v1/chat?page=1&pageSize=25&includeCommands=true'))).toBeDefined();
  });

  it('ViewerProfilePage lists IP history and linked shared accounts', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/viewers/v1')) return json(profile);
      if (url.endsWith('/api/v1/viewers/v1/ip-logs')) {
        return json({
          connections: [{ username: 'alpha', ip: '10.0.0.1', count: 3, lastUsedUtc: '2026-12-01T00:00:00Z' }],
          sharedAccounts: [{ username: 'bravo', ip: '10.0.0.1', count: 1, lastUsedUtc: '2026-12-01T00:00:00Z' }],
        });
      }
      return undefined;
    });

    renderAt('/community/viewers/edit?id=v1', <ViewerProfilePage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'IP & Security' }));
    expect(await screen.findByRole('link', { name: 'bravo' })).toHaveAttribute('href', '/community/viewers/edit?name=bravo');
    expect(screen.getAllByText('10.0.0.1')).toHaveLength(2);
  });

  it('SubscribersPage formats tiers, filters server-side, and links profiles', async () => {
    const spy = mockFetch((url) => {
      if (url.endsWith('/api/v1/subscribers/sync')) return json(idleSync);
      if (url.includes('/api/v1/subscribers?')) {
        return url.includes('filter=past') ? json(subscribersPage([])) : json(subscribersPage([subscriber()]));
      }
      return undefined;
    });

    renderAt('/community/subscribers', <SubscribersPage />);

    expect(await screen.findByText('Tier 3')).toBeInTheDocument();
    expect(screen.getByText('Gifted')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View profile of Alpha' })).toHaveAttribute('href', '/community/viewers/edit?id=v1');
    expect(findCall(spy, (u) => u.includes('sortBy=totalmonths') && u.includes('descending=true'))).toBeDefined();

    fireEvent.click(screen.getByText('Past (2)'));
    expect(await screen.findByText('No past subscribers recorded yet.')).toBeInTheDocument();
  });

  it('SubscribersPage saves months with total raised to at least the streak', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/subscribers/s1/months') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/api/v1/subscribers/sync')) return json(idleSync);
      if (url.includes('/api/v1/subscribers?')) return json(subscribersPage([subscriber({ totalMonths: 2, consecutiveMonths: 1 })]));
      return undefined;
    });

    renderAt('/community/subscribers', <SubscribersPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit months for Alpha' }));
    const dialog = await screen.findByRole('dialog');
    const streak = within(dialog).getByLabelText('Consecutive Months (Streak)');
    fireEvent.change(streak, { target: { value: '5000' } });
    fireEvent.blur(streak);
    await waitFor(() => expect(streak).toHaveValue('1000'));
    expect(within(dialog).getByText(/will be saved as 1000/)).toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/subscribers/s1/months') && i?.method === 'PUT');
      expect(call?.[1]?.body).toBe(JSON.stringify({ totalMonths: 1000, consecutiveMonths: 1000 }));
    });
  });

  it('SubscribersPage starts a sync and reports the result when it finishes', async () => {
    let syncPolls = 0;
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/subscribers/sync') && init?.method === 'POST') {
        return json({ isRunning: true, canCancel: true, lastResult: null, lastError: null }, 202);
      }
      if (url.endsWith('/api/v1/subscribers/sync')) {
        syncPolls += 1;
        if (syncPolls === 1) return json(idleSync);
        return json({
          isRunning: false,
          canCancel: false,
          lastResult: {
            totalTwitchSubscribers: 9,
            subPoints: 12,
            addedCount: 2,
            updatedCount: 7,
            markedPastCount: 1,
            completedAtUtc: '2026-12-01T00:00:00Z',
          },
          lastError: null,
        });
      }
      if (url.includes('/api/v1/subscribers?')) return json(subscribersPage([subscriber()]));
      return undefined;
    });

    renderAt('/community/subscribers', <SubscribersPage />);

    await screen.findByText('Tier 3');
    fireEvent.click(screen.getByRole('button', { name: 'Sync from Twitch' }));
    expect(await screen.findByText('Synced 9 subscribers (2 added, 1 ended).', undefined, { timeout: 4000 })).toBeInTheDocument();
    expect(findCall(spy, (u, i) => u.endsWith('/subscribers/sync') && i?.method === 'POST')).toBeDefined();
  });

  it('SubscribersPage is restricted to Streamers and Editors', async () => {
    mockFetch(() => undefined, ['Moderator']);

    renderAt('/community/subscribers', <SubscribersPage />);

    expect(await screen.findByText('Only Streamers and Editors can access this page.')).toBeInTheDocument();
  });

  it('ManageQuotesPage shows a disabled notice when the feature is off', async () => {
    mockFetch((url) => (url.endsWith('/api/v1/quotes/manage') ? json({ featureEnabled: false, items: [] }) : undefined), ['Moderator']);

    renderAt('/community/quotes', <ManageQuotesPage />);

    expect(await screen.findByText('The Quote System feature is currently disabled.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Add Quote' })).toBeDisabled();
  });

  it('ManageQuotesPage searches by number and adds a quote credited to the current user', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/quotes/manage') && init?.method === 'POST') {
        return json({ id: 'q3', number: 3, quote: 'New one', game: '', createdBy: 'Streamer1', createdOn: '2026-12-01T00:00:00Z' }, 201);
      }
      if (url.endsWith('/api/v1/quotes/manage')) {
        return json({
          featureEnabled: true,
          items: [
            { id: 'q2', number: 2, quote: 'Second quote', game: 'Space Game', createdBy: 'mod', createdOn: '2026-11-02T00:00:00Z' },
            { id: 'q1', number: 1, quote: 'First quote', game: '', createdBy: 'mod', createdOn: '2026-11-01T00:00:00Z' },
          ],
        });
      }
      return undefined;
    });

    renderAt('/community/quotes', <ManageQuotesPage />);

    const table = await screen.findByRole('table');
    expect(within(table).getByText('Second quote')).toBeInTheDocument();
    expect(within(table).getByText('No game')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Search quotes'), { target: { value: '#1' } });
    expect(within(table).queryByText('Second quote')).not.toBeInTheDocument();
    expect(within(table).getByText('First quote')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Add Quote' }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByLabelText('Created By')).toHaveValue('Streamer1');
    expect(within(dialog).getByText('Quote text is required.')).toBeInTheDocument();
    fireEvent.change(within(dialog).getByRole('textbox', { name: /Quote/ }), { target: { value: 'New one' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add Quote' }));

    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/api/v1/quotes/manage') && i?.method === 'POST');
      expect(call?.[1]?.body).toBe(JSON.stringify({ quote: 'New one', game: '', createdBy: 'Streamer1' }));
    });
  });

  it('ManageQuotesPage edits only quote and game, and confirms deletes', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/api/v1/quotes/manage/q1') && init?.method === 'PUT') {
        return json({ id: 'q1', number: 1, quote: 'Edited', game: 'G', createdBy: 'mod', createdOn: '2026-11-01T00:00:00Z' });
      }
      if (url.endsWith('/api/v1/quotes/manage/q1') && init?.method === 'DELETE') return noContent();
      if (url.endsWith('/api/v1/quotes/manage')) {
        return json({
          featureEnabled: true,
          items: [{ id: 'q1', number: 1, quote: 'First quote', game: '', createdBy: 'mod', createdOn: '2026-11-01T00:00:00Z' }],
        });
      }
      return undefined;
    });

    renderAt('/community/quotes', <ManageQuotesPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Edit quote #1' }));
    let dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByLabelText('Created By')).toHaveAttribute('readonly');
    fireEvent.change(within(dialog).getByRole('textbox', { name: /Quote/ }), { target: { value: 'Edited' } });
    fireEvent.change(within(dialog).getByLabelText('Game'), { target: { value: 'G' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    await waitFor(() => {
      const call = findCall(spy, (u, i) => u.endsWith('/quotes/manage/q1') && i?.method === 'PUT');
      expect(call?.[1]?.body).toBe(JSON.stringify({ quote: 'Edited', game: 'G' }));
    });

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Delete quote #1' }));
    dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('Are you sure you want to delete quote #1 ("First quote")?')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete' }));
    await waitFor(() => expect(findCall(spy, (u, i) => u.endsWith('/quotes/manage/q1') && i?.method === 'DELETE')).toBeDefined());
  });

  it('KnownBotsPage treats a 404 on remove as already removed and refreshes the list', async () => {
    let listCalls = 0;
    mockFetch((url, init) => {
      if (url.endsWith('/api/v1/known-bots/b1') && init?.method === 'DELETE') return json({ title: 'Not found', detail: 'Gone' }, 404);
      if (url.endsWith('/api/v1/known-bots')) {
        listCalls += 1;
        return json(listCalls === 1 ? [{ id: 'b1', username: 'nightbot' }] : []);
      }
      return undefined;
    });

    renderAt('/community/known-bots', <KnownBotsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Remove nightbot' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Remove' }));

    expect(await screen.findByText('No known bots configured yet.')).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(screen.queryByText('Remove Failed')).not.toBeInTheDocument();
  });

  it('ManageQuotesPage filters by game, including a game literally named like the no-game option', async () => {
    mockFetch((url) =>
      url.endsWith('/api/v1/quotes/manage')
        ? json({
            featureEnabled: true,
            items: [
              { id: 'q2', number: 2, quote: 'Odd game quote', game: 'none', createdBy: 'mod', createdOn: '2026-11-02T00:00:00Z' },
              { id: 'q1', number: 1, quote: 'Gameless quote', game: '', createdBy: 'mod', createdOn: '2026-11-01T00:00:00Z' },
            ],
          })
        : undefined
    );

    renderAt('/community/quotes', <ManageQuotesPage />);

    const table = await screen.findByRole('table');
    const gameFilter = screen.getByPlaceholderText('All games');
    fireEvent.change(gameFilter, { target: { value: 'No game' } });
    fireEvent.click(await screen.findByRole('option', { name: 'No game', hidden: true }));
    expect(within(table).getByText('Gameless quote')).toBeInTheDocument();
    expect(within(table).queryByText('Odd game quote')).not.toBeInTheDocument();

    fireEvent.change(gameFilter, { target: { value: 'none' } });
    fireEvent.click(await screen.findByRole('option', { name: 'none', hidden: true }));
    expect(within(table).getByText('Odd game quote')).toBeInTheDocument();
    expect(within(table).queryByText('Gameless quote')).not.toBeInTheDocument();
  });

  it('SubscribersPage returns to the last valid page when results shrink', async () => {
    const spy = mockFetch((url) => {
      if (url.endsWith('/api/v1/subscribers/sync')) return json(idleSync);
      if (url.includes('/api/v1/subscribers?')) {
        if (url.includes('page=2')) return json({ ...subscribersPage([]), totalCount: 1, page: 2 });
        return json({ ...subscribersPage([subscriber()]), totalCount: 30 });
      }
      return undefined;
    });

    renderAt('/community/subscribers', <SubscribersPage />);

    await screen.findByText('Tier 3');
    fireEvent.click(screen.getByRole('button', { name: '2' }));

    await waitFor(() => expect(findCall(spy, (u) => u.includes('page=2'))).toBeDefined());
    expect(await screen.findByText('Tier 3')).toBeInTheDocument();
    expect(screen.queryByText(/No current subscribers tracked yet/)).not.toBeInTheDocument();
  });

  it('SubscribersPage refreshes sync status when starting a sync conflicts', async () => {
    let syncPolls = 0;
    mockFetch((url, init) => {
      if (url.endsWith('/api/v1/subscribers/sync') && init?.method === 'POST') {
        return json({ title: 'Sync in progress', detail: 'A subscriber sync is already running.' }, 409);
      }
      if (url.endsWith('/api/v1/subscribers/sync')) {
        syncPolls += 1;
        return json(syncPolls === 1 ? idleSync : { ...idleSync, isRunning: true });
      }
      if (url.includes('/api/v1/subscribers?')) return json(subscribersPage([subscriber()]));
      return undefined;
    });

    renderAt('/community/subscribers', <SubscribersPage />);

    await screen.findByText('Tier 3');
    fireEvent.click(screen.getByRole('button', { name: 'Sync from Twitch' }));
    expect(await screen.findByText('A subscriber sync is already running.')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Sync from Twitch' })).toBeDisabled());
  });

  it('SubscribersPage refreshes stale idle status when the list reports a running sync', async () => {
    let syncPolls = 0;
    mockFetch((url) => {
      if (url.endsWith('/api/v1/subscribers/sync')) {
        syncPolls += 1;
        return json(syncPolls === 1 ? idleSync : { ...idleSync, isRunning: true });
      }
      if (url.includes('/api/v1/subscribers?')) {
        return json({ ...subscribersPage([subscriber()]), sync: { ...idleSync, isRunning: true } });
      }
      return undefined;
    });

    renderAt('/community/subscribers', <SubscribersPage />);

    await screen.findByText('Tier 3');
    await waitFor(() => expect(syncPolls).toBeGreaterThan(1));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Sync from Twitch' })).toBeDisabled());
  });

  it('ViewerProfilePage resets tabs when navigating to another viewer', async () => {
    mockFetch((url) => {
      if (url.endsWith('/api/v1/viewers/v1')) return json(profile);
      if (url.endsWith('/api/v1/viewers/by-name/bravo')) return json({ ...profile, id: 'v2', username: 'bravo', displayName: 'Bravo' });
      if (url.endsWith('/api/v1/viewers/v1/ip-logs')) {
        return json({ connections: [], sharedAccounts: [{ username: 'bravo', ip: '10.0.0.1', count: 1, lastUsedUtc: '2026-12-01T00:00:00Z' }] });
      }
      return undefined;
    });

    renderAt('/community/viewers/edit?id=v1', <ViewerProfilePage />);

    fireEvent.click(await screen.findByRole('tab', { name: 'IP & Security' }));
    fireEvent.click(await screen.findByRole('link', { name: 'bravo' }));

    expect(await screen.findByRole('heading', { name: 'Bravo' })).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Profile' })).toHaveAttribute('aria-selected', 'true');
  });
});
