import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { BackupsPage } from './BackupsPage';
import { UpdatesLogsPage } from './UpdatesLogsPage';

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

function backup(overrides: Record<string, unknown> = {}) {
  return {
    name: 'backup_20260101.zip',
    createdAtUtc: '2026-01-01T00:00:00Z',
    sizeBytes: 2048,
    formatVersion: 2,
    latestMigrationId: '20260101000000_InitialCreateLongName',
    tableCount: 3,
    totalRows: 1234,
    canRestore: true,
    ...overrides,
  };
}

const retention = { countToKeep: 15, daysToKeep: 15, chatHistoryMonths: 12 };

function backupsHandler(list: unknown, extra?: Handler): Handler {
  return (url, init) => {
    const method = init?.method ?? 'GET';
    const handled = extra?.(url, init);
    if (handled) return handled;
    if (url.endsWith('/api/v1/admin/backups/retention') && method === 'GET') return json(retention);
    if (url.endsWith('/api/v1/admin/backups') && method === 'GET') return json(list);
    return undefined;
  };
}

function release(overrides: Record<string, unknown> = {}) {
  return {
    tagName: 'v1.1.0',
    version: '1.1.0',
    title: 'Version 1.1.0',
    bodyHtml: '<p>Stable notes</p>',
    publishedAt: '2026-02-01T00:00:00Z',
    htmlUrl: 'https://example.com/releases/v1.1.0',
    isPreRelease: false,
    isCurrent: false,
    isLatest: true,
    ...overrides,
  };
}

function updateStatus(overrides: Record<string, unknown> = {}) {
  return {
    currentVersion: '1.0.0',
    currentRid: 'linux-x64',
    latestVersion: '1.1.0',
    isUpToDate: false,
    canUserInitiateUpdate: true,
    updateBlockedReason: null,
    hasRecoveryBundle: false,
    latestRecoveryBundleName: null,
    includePreviewReleases: false,
    latestReleaseNotesHtml: null,
    releases: [
      release(),
      release({ tagName: 'v1.2.0-beta', version: '1.2.0-beta', title: 'Beta build', bodyHtml: '<p>Beta notes</p>', isPreRelease: true, isLatest: false }),
      release({ tagName: 'v1.0.0', version: '1.0.0', title: 'Version 1.0.0', bodyHtml: '<p>Old notes</p>', isLatest: false, isCurrent: true }),
    ],
    latestLog: { name: 'all_20260201.log', sizeBytes: 4096, lastWriteUtc: '2026-02-01T00:00:00Z' },
    ...overrides,
  };
}

const idleProgress = { isRunning: false, message: null, percent: null, lastOutcome: null };

afterEach(() => {
  vi.restoreAllMocks();
  notifications.clean();
  notifications.cleanQueue();
});

describe('BackupsPage', () => {
  it('lists backups with download links and blocks restoring legacy archives', async () => {
    mockFetch(backupsHandler({ backups: [backup(), backup({ name: 'legacy.zip', formatVersion: null, latestMigrationId: null, tableCount: null, totalRows: null, canRestore: false })], isBusy: false }));

    renderWithProviders(<BackupsPage />);

    expect(await screen.findByText('backup_20260101.zip')).toBeInTheDocument();
    expect(screen.getByText('Existing Backups (2)')).toBeInTheDocument();
    expect(screen.getByText('1,234')).toBeInTheDocument();
    expect(screen.getByText('20260101000000_Initi...')).toBeInTheDocument();
    expect(screen.getByText('Legacy / Unsupported')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Restore legacy.zip' })).toBeDisabled();
    expect(screen.getByRole('link', { name: 'Download legacy.zip' })).toHaveAttribute('href', '/api/v1/admin/backups/legacy.zip/download');
  });

  it('restores a backup after confirmation', async () => {
    const spy = mockFetch(
      backupsHandler({ backups: [backup()], isBusy: false }, (url, init) =>
        url.includes('/restore') && init?.method === 'POST' ? noContent() : undefined
      )
    );

    renderWithProviders(<BackupsPage />);
    fireEvent.click(await screen.findByRole('button', { name: 'Restore backup_20260101.zip' }));

    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText(/will wipe current data/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Restore' }));

    expect(await screen.findByText('Database restored successfully.')).toBeInTheDocument();
    expect(findCall(spy, 'POST', '/api/v1/admin/backups/backup_20260101.zip/restore')).toBeDefined();
  });

  it('tells the user when another backup operation is running', async () => {
    mockFetch(
      backupsHandler({ backups: [], isBusy: false }, (url, init) =>
        url.endsWith('/api/v1/admin/backups') && init?.method === 'POST' ? problem(409, 'busy') : undefined
      )
    );

    renderWithProviders(<BackupsPage />);
    expect(await screen.findByText('No backups found')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Create Backup' }));

    expect(await screen.findByText('Another backup or restore is already running.')).toBeInTheDocument();
  });

  it('polls the backup list while the server reports a running operation', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let busy = true;
      mockFetch((url, init) => {
        if (url.endsWith('/api/v1/admin/backups') && (init?.method ?? 'GET') === 'GET') {
          const list = { backups: [], isBusy: busy };
          busy = false;
          return json(list);
        }
        return backupsHandler({ backups: [], isBusy: false })(url, init);
      });

      renderWithProviders(<BackupsPage />);
      expect(await screen.findByText('A backup or restore is currently running.')).toBeInTheDocument();

      await vi.advanceTimersByTimeAsync(3000);
      await waitFor(() => expect(screen.queryByText('A backup or restore is currently running.')).not.toBeInTheDocument());
    } finally {
      vi.useRealTimers();
    }
  });

  it('warns that the pre-restore safety backup is best-effort', async () => {
    mockFetch(backupsHandler({ backups: [backup()], isBusy: false }));
    renderWithProviders(<BackupsPage />);

    fireEvent.click(await screen.findByRole('button', { name: `Restore ${backup().name}` }));
    expect(await screen.findByText(/restore continues even if it fails/)).toBeInTheDocument();
  });

  it('uploads zip archives and rejects other files before sending', async () => {
    const spy = mockFetch(
      backupsHandler({ backups: [], isBusy: false }, (url, init) =>
        url.endsWith('/upload') && init?.method === 'POST' ? json(backup({ name: 'uploaded.zip' })) : undefined
      )
    );

    const { container } = renderWithProviders(<BackupsPage />);
    await screen.findByText('No backups found');
    const input = container.ownerDocument.querySelector('input[type="file"]') as HTMLInputElement;

    fireEvent.change(input, { target: { files: [new File(['x'], 'notes.txt', { type: 'text/plain' })] } });
    expect(await screen.findByText('Only .zip backup archives can be uploaded.')).toBeInTheDocument();
    expect(findCall(spy, 'POST', '/upload')).toBeUndefined();

    fireEvent.change(input, { target: { files: [new File(['zip'], 'uploaded.zip', { type: 'application/zip' })] } });
    expect(await screen.findByText(/uploaded\.zip validated/)).toBeInTheDocument();
    const call = findCall(spy, 'POST', '/upload');
    expect(call?.[1]?.body).toBeInstanceOf(FormData);
  });

  it('clamps retention values on blur and saves them', async () => {
    const spy = mockFetch(
      backupsHandler({ backups: [], isBusy: false }, (url, init) =>
        url.endsWith('/retention') && init?.method === 'PUT' ? json({ countToKeep: 1000, daysToKeep: 15, chatHistoryMonths: 12 }) : undefined
      )
    );

    renderWithProviders(<BackupsPage />);
    const count = await screen.findByLabelText('Max backups to keep');
    expect(screen.getByRole('button', { name: 'Save Settings' })).toBeDisabled();

    fireEvent.change(count, { target: { value: '5000' } });
    fireEvent.blur(count);
    await waitFor(() => expect(count).toHaveValue('1000'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Settings' }));

    expect(await screen.findByText('Backup retention settings saved.')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'PUT', '/retention'))).toEqual({ countToKeep: 1000, daysToKeep: 15, chatHistoryMonths: 12 });
  });

  it('shows a retry option when backups fail to load', async () => {
    mockFetch((url) => (url.endsWith('/api/v1/admin/backups') ? problem(500, 'Disk unavailable') : url.endsWith('/retention') ? json(retention) : undefined));

    renderWithProviders(<BackupsPage />);

    expect(await screen.findByText('Could not load backups')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
    expect(screen.queryByText('No backups found')).not.toBeInTheDocument();
  });

  it('is limited to the streamer', async () => {
    const spy = mockFetch(backupsHandler({ backups: [], isBusy: false }), ['Editor']);

    renderWithProviders(<BackupsPage />);

    expect(await screen.findByText('Only the Streamer can access this page.')).toBeInTheDocument();
    expect(findCall(spy, 'GET', '/api/v1/admin/backups')).toBeUndefined();
  });
});

describe('UpdatesLogsPage', () => {
  function updatesHandler(status: unknown, extra?: Handler): Handler {
    return (url, init) => {
      const handled = extra?.(url, init);
      if (handled) return handled;
      const method = init?.method ?? 'GET';
      if (url.endsWith('/api/v1/admin/updates/progress') && method === 'GET') return json(idleProgress);
      if (url.endsWith('/api/v1/admin/updates/updater-log') && method === 'GET') return json({ lastWriteUtc: null, runs: [] });
      if (url.endsWith('/api/v1/admin/updates') && method === 'GET') return json(status);
      return undefined;
    };
  }

  it('shows version status, hides pre-releases on the stable channel, and browses notes', async () => {
    mockFetch(updatesHandler(updateStatus()), ['Editor']);

    renderWithProviders(<UpdatesLogsPage />);

    expect(await screen.findByText('Update Available')).toBeInTheDocument();
    expect(screen.getByText('Showing 2 of 3 releases')).toBeInTheDocument();
    expect(screen.queryByText('v1.2.0-beta')).not.toBeInTheDocument();
    expect(screen.getByText('Stable notes')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /^v1\.0\.0/ }));
    expect(await screen.findByText('Old notes')).toBeInTheDocument();
    expect(screen.getByText('Installed Version')).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Filter releases'), { target: { value: 'nothing-matches' } });
    expect(await screen.findByText('No releases match your filter.')).toBeInTheDocument();

    expect(screen.getByRole('link', { name: /Download Latest Log/ })).toHaveAttribute('href', '/api/v1/admin/updates/logs/latest');
    expect(await screen.findByText('No update has run yet.')).toBeInTheDocument();
  });

  it('shows updater runs and filters to warnings and errors', async () => {
    const entry = (level: string, message: string) => ({ timestampUtc: '2026-12-02T10:00:00Z', level, message });
    mockFetch(
      updatesHandler(updateStatus(), (url) =>
        url.endsWith('/updater-log')
          ? json({
              lastWriteUtc: '2026-12-02T10:00:05Z',
              runs: [
                {
                  startedUtc: '2026-12-02T10:00:00Z',
                  warningCount: 1,
                  errorCount: 0,
                  entries: [entry('INF', 'Updater started.'), entry('WRN', "Failed to remove stale file 'wwwroot/a.js': Access denied")],
                },
                { startedUtc: '2026-12-01T10:00:00Z', warningCount: 0, errorCount: 0, entries: [entry('INF', 'Older run started.')] },
              ],
            })
          : undefined
      )
    );

    renderWithProviders(<UpdatesLogsPage />);

    expect(await screen.findByText(/Failed to remove stale file 'wwwroot\/a\.js'/)).toBeInTheDocument();
    expect(screen.getByText('1 warnings')).toBeInTheDocument();
    expect(screen.getByText(/Updater started\./)).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText('Only warnings and errors'));
    expect(screen.queryByText(/Updater started\./)).not.toBeInTheDocument();
    expect(screen.getByText(/Failed to remove stale file/)).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Update run'), { target: { value: '1' } });
    expect(await screen.findByText('No warnings or errors in this run.')).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText('Only warnings and errors'));
    expect(screen.getByText(/Older run started\./)).toBeInTheDocument();
  });

  it('shows a retry option when the updater log fails to load', async () => {
    let fails = true;
    mockFetch(
      updatesHandler(updateStatus(), (url) => {
        if (!url.endsWith('/updater-log') || !fails) return undefined;
        return problem(500, 'log down');
      })
    );

    renderWithProviders(<UpdatesLogsPage />);

    expect(await screen.findByText('Could not load the updater log')).toBeInTheDocument();
    fails = false;
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByText('No update has run yet.')).toBeInTheDocument();
  });

  it('saves the release channel preference', async () => {
    const spy = mockFetch(
      updatesHandler(updateStatus(), (url, init) =>
        url.endsWith('/channel') && init?.method === 'PUT' ? json(updateStatus({ includePreviewReleases: true })) : undefined
      )
    );

    renderWithProviders(<UpdatesLogsPage />);
    fireEvent.click(await screen.findByLabelText('Include pre-releases (Beta / Preview builds)'));

    expect(await screen.findByText('Update channel preference saved.')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'PUT', '/channel'))).toEqual({ includePreviewReleases: true });
    expect(await screen.findByText('v1.2.0-beta')).toBeInTheDocument();
  });

  it('starts an update after confirmation and reports the outcome', async () => {
    let polls = 0;
    const spy = mockFetch(
      updatesHandler(updateStatus(), (url, init) => {
        if (url.endsWith('/start') && init?.method === 'POST') {
          return json({ isRunning: true, message: 'Downloading update package...', percent: 20, lastOutcome: null }, 202);
        }
        if (url.endsWith('/progress') && spy.mock.calls.some(([u, i]) => String(u).endsWith('/start') && i?.method === 'POST')) {
          polls += 1;
          return json({
            isRunning: false,
            message: null,
            percent: null,
            lastOutcome: { started: false, message: 'Downloaded update package failed verification.', completedAtUtc: '2026-02-01T00:00:00Z' },
          });
        }
        return undefined;
      })
    );

    renderWithProviders(<UpdatesLogsPage />);
    fireEvent.click(await screen.findByRole('button', { name: 'Update Now' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Start Update' }));

    expect(await screen.findByText('Downloading update package...')).toBeInTheDocument();
    expect(await screen.findByText('Downloaded update package failed verification.', {}, { timeout: 3000 })).toBeInTheDocument();
    expect(polls).toBeGreaterThan(0);
  });

  it('reports progress failures and locks the channel switch while an update runs', async () => {
    let progressFails = true;
    mockFetch(
      updatesHandler(updateStatus(), (url) => {
        if (!url.endsWith('/api/v1/admin/updates/progress')) return undefined;
        if (progressFails) return problem(500, 'progress down');
        return json({ isRunning: true, message: 'Downloading', percent: 10, lastOutcome: null });
      })
    );

    renderWithProviders(<UpdatesLogsPage />);

    expect(await screen.findByText('Could not load update progress')).toBeInTheDocument();
    expect(screen.getByLabelText('Include pre-releases (Beta / Preview builds)')).toBeEnabled();

    progressFails = false;
    fireEvent.click(screen.getByRole('button', { name: /retry/i }));

    await waitFor(() => expect(screen.queryByText('Could not load update progress')).not.toBeInTheDocument());
    await waitFor(() => expect(screen.getByLabelText('Include pre-releases (Beta / Preview builds)')).toBeDisabled());
  });

  it('disables update and recovery actions when unavailable', async () => {
    mockFetch(updatesHandler(updateStatus({ canUserInitiateUpdate: false, updateBlockedReason: 'No compatible package.', latestLog: null })));

    renderWithProviders(<UpdatesLogsPage />);

    expect(await screen.findByText('No compatible package.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Update Now' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Restore Last Recovery' })).toBeDisabled();
    expect(screen.getByText('No all_*.log files were found.')).toBeInTheDocument();
  });

  it('shows a retry option when the status fails to load', async () => {
    mockFetch(updatesHandler(null, (url) => (url.endsWith('/api/v1/admin/updates') ? problem(500, 'boom') : undefined)));

    renderWithProviders(<UpdatesLogsPage />);

    expect(await screen.findByText('Could not load update status')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });
});
