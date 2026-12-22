import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AppSettingsPage } from './AppSettingsPage';

function renderWithProviders(ui: React.ReactElement, path = '/settings/app') {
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

function problem(status: number, detail: string) {
  return json({ title: 'Error', detail, status }, status);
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

const general = {
  applicationTitle: 'My Bot',
  defaultApplicationTitle: 'Penguin Twitch Bot',
  weatherDefaultLocation: 'Seattle',
  starCitizenReferralUrl: 'https://example.com/ref',
  defaultStarCitizenReferralUrl: 'https://example.com/default',
};

const retention = { chatHistoryMonths: 12, ipLogMonths: 6, ttsMaxAgeHours: 1, clipsMaxAgeDays: 30, usageAnalyticsDays: 365 };

const features = [
  { key: 'Core', displayName: 'Core Service', description: 'Always running', isCore: true, isEnabled: true, isRunning: true },
  { key: 'Tts', displayName: 'TTS Service', description: null, isCore: false, isEnabled: false, isRunning: false },
];

const jobs = [
  {
    name: 'TriggerBackupJob',
    label: 'Trigger Backup',
    note: null,
    enabled: true,
    cron: '0 0 12 * * ?',
    defaultCron: '0 0 12 * * ?',
    supportsRunOnStartup: false,
    runOnStartup: false,
    isCore: false,
  },
  {
    name: 'SyncSubscribersJob',
    label: 'Sync Subscribers',
    note: 'Scheduled runs only sync if a disconnect occurred since the last sync.',
    enabled: true,
    cron: '0 0 4 * * ?',
    defaultCron: '0 0 4 * * ?',
    supportsRunOnStartup: true,
    runOnStartup: true,
    isCore: false,
  },
  {
    name: 'UpdateRoles',
    label: 'Update Roles',
    note: null,
    enabled: true,
    cron: '0 0 * * * ?',
    defaultCron: '0 0 * * * ?',
    supportsRunOnStartup: false,
    runOnStartup: false,
    isCore: true,
  },
];

function defaults(extra?: Handler): Handler {
  return (url, init) => {
    const custom = extra?.(url, init);
    if (custom) return custom;
    if (url.endsWith('/app-settings/general')) return json(general);
    if (url.endsWith('/app-settings/retention')) return json(retention);
    if (url.endsWith('/app-settings/features')) return json(features);
    if (url.endsWith('/app-settings/jobs')) return json(jobs);
    return undefined;
  };
}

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

afterEach(() => {
  vi.restoreAllMocks();
  notifications.clean();
  notifications.cleanQueue();
});

describe('AppSettingsPage', () => {
  it('blocks editors', async () => {
    mockFetch(defaults(), ['Editor']);
    renderWithProviders(<AppSettingsPage />);
    expect(await screen.findByText(/streamer/i)).toBeInTheDocument();
    expect(screen.queryByText('Bot Settings')).not.toBeInTheDocument();
  });

  it('saves the application title only after it changes', async () => {
    const spy = mockFetch(defaults((url, init) => (url.endsWith('/general/title') && init?.method === 'PUT' ? json({ ...general, applicationTitle: 'New Bot' }) : undefined)));
    renderWithProviders(<AppSettingsPage />);

    const input = await screen.findByLabelText('Application Title');
    const save = screen.getByRole('button', { name: 'Save Application Title' });
    expect(save).toBeDisabled();

    fireEvent.change(input, { target: { value: 'New Bot' } });
    fireEvent.click(save);

    await waitFor(() => expect(bodyOf(findCall(spy, 'PUT', '/general/title'))).toEqual({ applicationTitle: 'New Bot' }));
    expect(await screen.findByText('Application title saved.')).toBeInTheDocument();
  });

  it('keeps other cards untouched when a save response carries stale values', async () => {
    mockFetch(
      defaults((url, init) =>
        url.endsWith('/general/title') && init?.method === 'PUT' ? json({ ...general, applicationTitle: 'New Bot', weatherDefaultLocation: 'Stale' }) : undefined
      )
    );
    renderWithProviders(<AppSettingsPage />);

    fireEvent.change(await screen.findByLabelText('Application Title'), { target: { value: 'New Bot' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Application Title' }));

    expect(await screen.findByText('Application title saved.')).toBeInTheDocument();
    expect(screen.getByLabelText('Default Location')).toHaveValue('Seattle');
  });

  it('shows the server error when a support link is rejected', async () => {
    mockFetch(defaults((url) => (url.endsWith('/general/support-links') ? problem(400, 'Star Citizen referral URL must be a full http or https URL.') : undefined)));
    renderWithProviders(<AppSettingsPage />);

    fireEvent.change(await screen.findByLabelText('Star Citizen Referral URL'), { target: { value: 'ftp://nope' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Support Link' }));

    expect(await screen.findByText(/full http or https URL/)).toBeInTheDocument();
  });

  it('shows retry when general settings fail to load', async () => {
    mockFetch(defaults((url) => (url.endsWith('/app-settings/general') ? problem(500, 'boom') : undefined)));
    renderWithProviders(<AppSettingsPage />);
    expect(await screen.findByText('Could not load general settings')).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: /Retry/ }).length).toBeGreaterThan(0);
  });

  it('clamps retention values on blur and saves all fields', async () => {
    const spy = mockFetch(defaults((url, init) => (url.endsWith('/retention') && init?.method === 'PUT' ? json({ ...retention, ipLogMonths: 120 }) : undefined)));
    renderWithProviders(<AppSettingsPage />, '/settings/app?tab=retention');

    const ip = await screen.findByLabelText('IP Log Months To Keep');
    fireEvent.change(ip, { target: { value: '500' } });
    fireEvent.blur(ip);
    fireEvent.click(screen.getByRole('button', { name: 'Save Retention Settings' }));

    await waitFor(() => expect(bodyOf(findCall(spy, 'PUT', '/app-settings/retention'))).toEqual({ ...retention, ipLogMonths: 120 }));
  });

  it('toggles optional features and keeps core features locked', async () => {
    const spy = mockFetch(
      defaults((url, init) =>
        url.endsWith('/features/Tts/enabled') && init?.method === 'PUT'
          ? json([features[0], { ...features[1], isEnabled: true, isRunning: true }])
          : undefined
      )
    );
    renderWithProviders(<AppSettingsPage />, '/settings/app?tab=features');

    expect(await screen.findByText('Always On')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Restart TTS Service' })).toBeDisabled();

    fireEvent.click(screen.getByRole('switch', { name: 'Enable TTS Service' }));

    await waitFor(() => expect(bodyOf(findCall(spy, 'PUT', '/features/Tts/enabled'))).toEqual({ enabled: true }));
    expect(await screen.findByText('TTS Service enabled.')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Restart TTS Service' })).toBeEnabled());
  });

  it('blocks saving blank crons and applies the builder output to a job', async () => {
    const spy = mockFetch(defaults((url, init) => (url.endsWith('/app-settings/jobs') && init?.method === 'PUT' ? json(jobs) : undefined)));
    renderWithProviders(<AppSettingsPage />, '/settings/app?tab=jobs');

    const cron = await screen.findByLabelText('Trigger Backup cron');
    expect(screen.getByText(jobs[1].note!)).toBeInTheDocument();
    expect(screen.queryByRole('switch', { name: 'Run Trigger Backup on startup' })).not.toBeInTheDocument();
    expect(screen.queryByRole('switch', { name: 'Enable Update Roles' })).not.toBeInTheDocument();
    expect(screen.getByLabelText('Update Roles cron')).toBeEnabled();

    fireEvent.change(cron, { target: { value: ' ' } });
    expect(await screen.findByText('Cron is required.')).toBeInTheDocument();
    const save = screen.getByRole('button', { name: 'Save Scheduled Job Settings' });
    expect(save).toBeDisabled();

    fireEvent.click(screen.getByRole('combobox', { name: 'Target Job' }));
    fireEvent.click(await screen.findByText('Trigger Backup', { selector: '[role="option"] span' }));
    expect(screen.getByTestId('generated-cron')).toHaveTextContent('0 0 12 * * ?');
    fireEvent.click(screen.getByRole('button', { name: 'Apply to Job' }));

    await waitFor(() => expect(save).toBeEnabled());
    fireEvent.click(save);

    await waitFor(() => {
      const body = bodyOf(findCall(spy, 'PUT', '/app-settings/jobs'));
      expect(body.jobs[0]).toEqual({ name: 'TriggerBackupJob', enabled: true, cron: '0 0 12 * * ?', runOnStartup: false });
    });
    expect(await screen.findByText(/Restart the bot to apply changes/)).toBeInTheDocument();
  });

  it('refreshes the emote cache', async () => {
    mockFetch(defaults((url) => (url.endsWith('/emotes/refresh') ? json({ count: 42 }) : undefined)));
    renderWithProviders(<AppSettingsPage />, '/settings/app?tab=jobs');

    const table = await screen.findByRole('table');
    expect(within(table).getByText('Trigger Backup')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Refresh Emote Cache Now' }));

    expect(await screen.findByText('Emote cache refreshed with 42 emotes.')).toBeInTheDocument();
  });
});
