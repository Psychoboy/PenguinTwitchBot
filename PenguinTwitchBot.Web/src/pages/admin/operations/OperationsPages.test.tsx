import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { FollowerSyncPage } from './FollowerSyncPage';
import { ObsConnectionsPage } from './ObsConnectionsPage';
import { ValidationStatusPage } from './ValidationStatusPage';
import { WebSocketSettingsPage } from './WebSocketSettingsPage';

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

function problem(status: number, detail: string) {
  return json({ title: 'Error', detail, status }, status);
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

function findCall(spy: ReturnType<typeof mockFetch>, method: string, fragment: string) {
  return spy.mock.calls.find(([input, init]) => String(input).includes(fragment) && (init?.method ?? 'GET') === method);
}

function bodyOf(call: ReturnType<typeof findCall>) {
  return JSON.parse(String(call?.[1]?.body ?? '{}'));
}

function obsConnection(overrides: Record<string, unknown> = {}) {
  return {
    id: 'obs-1',
    name: 'Main OBS',
    url: 'ws://localhost:4455',
    hasPassword: true,
    enabled: true,
    isConnected: false,
    lastConnectedUtc: null,
    lastError: 'Connection refused',
    ...overrides,
  };
}

function syncStatus(overrides: Record<string, unknown> = {}) {
  return {
    isRunning: false,
    canCancel: false,
    startedHere: false,
    removesUnfollowed: null,
    progress: null,
    lastResult: null,
    lastError: null,
    ...overrides,
  };
}

function followersHandler(extra: Handler = () => undefined): Handler {
  return (url, init) => {
    const handled = extra(url, init);
    if (handled) return handled;
    if (url.includes('/admin/followers/lookup-setting')) return json({ checkLocalTableFirst: true });
    if (url.includes('/admin/followers/schedule')) {
      return json({ enabled: false, intervalDays: 30, removeUnfollowed: false, lastScheduledRunUtc: null, nextScheduledRunUtc: null });
    }
    if (url.includes('/admin/followers/sync')) return json(syncStatus());
    if (url.includes('/admin/followers')) {
      return json({
        items: [
          {
            id: 'f1',
            username: 'penguinfan',
            displayName: 'PenguinFan',
            followDateUtc: '2026-01-01T00:00:00Z',
            viewerId: 'v1',
            lastSeenUtc: null,
            isSub: true,
            isVip: false,
            isMod: false,
            isBroadcaster: false,
          },
        ],
        totalCount: 1,
        persistedCount: 1234,
        page: 1,
        pageSize: 25,
      });
    }
    return undefined;
  };
}

function wsStatus(global = 1000, perSocket = 100) {
  return {
    globalQueueDepth: 2,
    globalQueueCapacity: global,
    perSocketQueueCapacity: perSocket,
    maxGlobalQueueCapacity: 100000,
    maxPerSocketQueueCapacity: 10000,
    connections: [
      { id: 'c1', displayName: 'Alerts Overlay', state: 'Open', sentMessages: 12, droppedMessages: 1, peakPendingMessages: 4, topics: [] },
    ],
  };
}

function validationResult() {
  return {
    validationDateUtc: '2026-12-01T00:00:00Z',
    errorCount: 1,
    warningCount: 1,
    infoCount: 0,
    ignoredCount: 0,
    stats: { Actions: 12 },
    issues: [
      {
        key: 'k-error',
        severity: 'Error',
        entityType: 'Trigger',
        entityName: 'On follow',
        message: 'Trigger points at a deleted action',
        suggestion: 'Pick another action',
        link: '/actions/manage?actionId=a1',
        relatedActionName: 'Alerts',
        ignored: false,
      },
      {
        key: 'k-warning',
        severity: 'Warning',
        entityType: 'Command',
        entityName: '!hug',
        message: 'Command has no response',
        suggestion: null,
        link: '/actions/commands',
        relatedActionName: null,
        ignored: false,
      },
    ],
  };
}

describe('CP-4.1 Operations pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    notifications.clean();
    notifications.cleanQueue();
  });

  it('ObsConnectionsPage keeps, replaces, or clears the saved password on edit', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/obs-connections/obs-1') && init?.method === 'PUT') return json(obsConnection());
      if (url.includes('/obs-connections')) return json([obsConnection()]);
      return undefined;
    });
    renderWithProviders(<ObsConnectionsPage />);

    expect(await screen.findByText('Error: Connection refused')).toBeInTheDocument();
    expect(screen.getByText('Disconnected')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Edit Main OBS' }));
    let dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByLabelText('Password')).toHaveValue('');
    expect(within(dialog).getByLabelText('Password')).toHaveAttribute('placeholder', '••••••••••••');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(findCall(spy, 'PUT', '/obs-connections/obs-1')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/obs-connections/obs-1'))).toEqual({
      name: 'Main OBS',
      url: 'ws://localhost:4455',
      password: null,
      enabled: true,
    });
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());

    spy.mockClear();
    fireEvent.click(screen.getByRole('button', { name: 'Edit Main OBS' }));
    dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByLabelText('Remove the saved password'));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(findCall(spy, 'PUT', '/obs-connections/obs-1')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/obs-connections/obs-1')).password).toBe('');
  });

  it('ObsConnectionsPage validates the websocket URL and reports test results', async () => {
    mockFetch((url, init) => {
      if (url.includes('/obs-connections/obs-1/test') && init?.method === 'POST') return json({ success: false });
      if (url.includes('/obs-connections')) return json([obsConnection()]);
      return undefined;
    });
    renderWithProviders(<ObsConnectionsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Test Main OBS' }));
    expect(await screen.findByText("Failed to connect to 'Main OBS'.")).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Add Connection' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Connection Name/), { target: { value: 'Stream PC' } });
    fireEvent.change(within(dialog).getByLabelText(/WebSocket URL/), { target: { value: 'http://localhost' } });
    expect(await within(dialog).findByText('WebSocket URL must start with ws:// or wss://.')).toBeInTheDocument();
  });

  it('ObsConnectionsPage switches to editing the created connection when the form changed mid-save', async () => {
    let finishCreate: (response: Response) => void = () => {};
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/obs-connections') && init?.method === 'POST') {
        return new Promise<Response>((resolve) => {
          finishCreate = resolve;
        });
      }
      if (url.includes('/obs-connections/obs-2') && init?.method === 'PUT') return json(obsConnection({ id: 'obs-2', name: 'Stream PC 2' }));
      if (url.includes('/obs-connections')) return json([obsConnection()]);
      return undefined;
    });
    renderWithProviders(<ObsConnectionsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Add Connection' }));
    const dialog = await screen.findByRole('dialog');
    const name = within(dialog).getByLabelText(/Connection Name/);
    fireEvent.change(name, { target: { value: 'Stream PC' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add' }));
    await waitFor(() => expect(findCall(spy, 'POST', '/obs-connections')).toBeTruthy());
    fireEvent.change(name, { target: { value: 'Stream PC 2' } });

    finishCreate(new Response(JSON.stringify(obsConnection({ id: 'obs-2', name: 'Stream PC' })), { status: 200, headers: { 'Content-Type': 'application/json' } }));
    const save = await within(dialog).findByRole('button', { name: 'Save' });
    await waitFor(() => expect(save).toBeEnabled());
    fireEvent.click(save);

    await waitFor(() => expect(findCall(spy, 'PUT', '/obs-connections/obs-2')).toBeTruthy());
    expect(spy.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(1);
  });

  it('FollowerSyncPage confirms a full resync, tracks progress, and reports completion', async () => {
    let status = syncStatus();
    const spy = mockFetch(
      followersHandler((url, init) => {
        if (url.endsWith('/admin/followers/sync') && init?.method === 'POST') {
          status = syncStatus({ isRunning: true, canCancel: true, startedHere: true, removesUnfollowed: true, progress: { fetchedCount: 50, totalExpected: 200 } });
          return json(status, 202);
        }
        if (url.endsWith('/admin/followers/sync')) return json(status);
        return undefined;
      })
    );
    renderWithProviders(<FollowerSyncPage />);

    expect(await screen.findByText('1,234')).toBeInTheDocument();
    expect(screen.getByText('PenguinFan')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View Profile' })).toHaveAttribute('href', '/community/viewers/edit?id=v1');

    fireEvent.click(screen.getByRole('button', { name: 'Full Resync' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Full Resync' }));

    await waitFor(() => expect(findCall(spy, 'POST', '/admin/followers/sync')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'POST', '/admin/followers/sync'))).toEqual({ removeUnfollowed: true });
    expect(await screen.findByText('50 / 200')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cancel follower sync' })).toBeInTheDocument();

    status = syncStatus({
      lastResult: {
        totalTwitchFollowers: 200,
        addedCount: 5,
        updatedCount: 1,
        existingCount: 190,
        totalPersistedFollowers: 196,
        removedCount: 4,
        removedUnfollowed: true,
        completedAtUtc: new Date().toISOString(),
      },
    });
    expect(await screen.findByText('Full Resync Complete', {}, { timeout: 4000 })).toBeInTheDocument();
  });

  it('FollowerSyncPage refreshes the follower list when a sync finishes elsewhere', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let status = syncStatus();
      const spy = mockFetch(followersHandler((url) => (url.endsWith('/admin/followers/sync') ? json(status) : undefined)));
      const listCalls = () => spy.mock.calls.filter(([input]) => /\/admin\/followers\?/.test(String(input))).length;
      renderWithProviders(<FollowerSyncPage />);

      expect(await screen.findByText('PenguinFan')).toBeInTheDocument();
      const before = listCalls();
      status = syncStatus({
        lastResult: {
          totalTwitchFollowers: 200,
          addedCount: 5,
          updatedCount: 1,
          existingCount: 190,
          totalPersistedFollowers: 196,
          removedCount: 0,
          removedUnfollowed: false,
          completedAtUtc: new Date().toISOString(),
        },
      });

      await vi.advanceTimersByTimeAsync(30000);
      await waitFor(() => expect(listCalls()).toBeGreaterThan(before));
      expect(screen.queryByText('Sync Complete')).not.toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });

  it('FollowerSyncPage saves the schedule with the chosen interval and mode', async () => {
    const spy = mockFetch(
      followersHandler((url, init) =>
        url.includes('/admin/followers/schedule') && init?.method === 'PUT'
          ? json({ enabled: true, intervalDays: 7, removeUnfollowed: false, lastScheduledRunUtc: '2026-12-01T00:00:00Z', nextScheduledRunUtc: '2026-12-08T00:00:00Z' })
          : undefined
      )
    );
    renderWithProviders(<FollowerSyncPage />);

    const save = await screen.findByRole('button', { name: 'Save Schedule' });
    expect(save).toBeDisabled();
    fireEvent.click(screen.getByLabelText('Enable scheduled sync'));
    const [frequency] = screen.getAllByLabelText('Frequency', { selector: 'input' });
    fireEvent.change(frequency, { target: { value: 'Week' } });
    fireEvent.click(await screen.findByRole('option', { name: 'Weekly (every 7 days)', hidden: true }));
    fireEvent.click(save);

    await waitFor(() => expect(findCall(spy, 'PUT', '/admin/followers/schedule')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/admin/followers/schedule'))).toEqual({ enabled: true, intervalDays: 7, removeUnfollowed: false });
    expect(await screen.findByText('Scheduled follower sync saved (every 7 days).')).toBeInTheDocument();
  });

  it('WebSocketSettingsPage is restricted to the streamer', async () => {
    mockFetch(() => json(wsStatus()), ['Editor']);
    renderWithProviders(<WebSocketSettingsPage />);
    expect(await screen.findByText('Access Restricted')).toBeInTheDocument();
  });

  it('WebSocketSettingsPage keeps edits across refreshes and applies after confirmation', async () => {
    let global = 1000;
    const spy = mockFetch((url, init) => {
      if (url.includes('/admin/websockets/settings') && init?.method === 'PUT') {
        const body = JSON.parse(String(init.body));
        global = body.globalQueueCapacity;
        return json(wsStatus(global, body.perSocketQueueCapacity));
      }
      if (url.includes('/admin/websockets')) return json(wsStatus(global));
      return undefined;
    });
    renderWithProviders(<WebSocketSettingsPage />);

    const input = await screen.findByLabelText('Global queue capacity');
    expect(screen.getByText('Alerts Overlay')).toBeInTheDocument();
    fireEvent.change(input, { target: { value: '250000' } });
    fireEvent.blur(input);
    await waitFor(() => expect(screen.getByLabelText('Global queue capacity')).toHaveValue('100,000'));

    global = 2000;
    fireEvent.click(screen.getByRole('button', { name: 'Refresh' }));
    await waitFor(() => expect(screen.getByText('2 / 2,000')).toBeInTheDocument());
    expect(screen.getByLabelText('Global queue capacity')).toHaveValue('100,000');

    fireEvent.click(screen.getByRole('button', { name: 'Apply and reconnect clients' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Apply and reconnect' }));
    await waitFor(() => expect(findCall(spy, 'PUT', '/admin/websockets/settings')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/admin/websockets/settings'))).toEqual({ globalQueueCapacity: 100000, perSocketQueueCapacity: 100 });
  });

  it('ValidationStatusPage runs automatically on first visit and filters by severity', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/admin/validation/run') && init?.method === 'POST') return json(validationResult());
      if (url.includes('/admin/validation')) return json({ isRunning: false, result: null });
      return undefined;
    });
    renderWithProviders(<ValidationStatusPage />);

    expect(await screen.findByText('Some things need fixing')).toBeInTheDocument();
    expect(findCall(spy, 'POST', '/admin/validation/run')).toBeTruthy();
    expect(screen.getByText('in Alerts')).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Fix' })[0]).toHaveAttribute('href', '/actions/manage?actionId=a1');

    fireEvent.click(screen.getByRole('button', { name: 'Filter Warnings' }));
    expect(screen.queryByText('Trigger points at a deleted action')).not.toBeInTheDocument();
    expect(screen.getByText('Command has no response')).toBeInTheDocument();
  });

  it('ValidationStatusPage ignores an issue and updates the totals', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/admin/validation/ignored') && init?.method === 'PUT') return noContent();
      if (url.includes('/admin/validation')) return json({ isRunning: false, result: validationResult() });
      return undefined;
    });
    renderWithProviders(<ValidationStatusPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Ignore On follow' }));
    await waitFor(() => expect(findCall(spy, 'PUT', '/admin/validation/ignored')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/admin/validation/ignored'))).toEqual({ key: 'k-error', ignored: true });
    expect(await screen.findByText('Mostly good, a few things to look at')).toBeInTheDocument();
    expect(screen.queryByText('Trigger points at a deleted action')).not.toBeInTheDocument();
    expect(findCall(spy, 'POST', '/admin/validation/run')).toBeUndefined();
  });

  it('ValidationStatusPage polls while a run started elsewhere is in progress', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let state: { isRunning: boolean; result: unknown } = { isRunning: true, result: null };
      const spy = mockFetch((url) => (url.includes('/admin/validation') ? json(state) : undefined));
      renderWithProviders(<ValidationStatusPage />);

      await waitFor(() => expect(findCall(spy, 'GET', '/admin/validation')).toBeTruthy());
      state = { isRunning: false, result: validationResult() };
      await vi.advanceTimersByTimeAsync(2000);

      expect(await screen.findByText('Some things need fixing')).toBeInTheDocument();
      expect(findCall(spy, 'POST', '/admin/validation/run')).toBeUndefined();
    } finally {
      vi.useRealTimers();
    }
  });

  it('ValidationStatusPage shows Retry when loading fails', async () => {
    mockFetch((url) => (url.includes('/admin/validation') ? problem(500, 'boom') : undefined));
    renderWithProviders(<ValidationStatusPage />);
    expect(await screen.findByRole('button', { name: /retry/i })).toBeInTheDocument();
    expect(screen.queryByText('Run a validation to see results.')).not.toBeInTheDocument();
  });
});
