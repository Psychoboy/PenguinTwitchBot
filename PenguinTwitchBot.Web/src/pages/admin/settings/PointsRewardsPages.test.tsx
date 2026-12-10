import { MantineProvider } from '@mantine/core';
import { Notifications, notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AnnouncementsPage } from './AnnouncementsPage';
import { LoyaltyBonusesPage } from './LoyaltyBonusesPage';
import { buildRaidRewardPreview, RaidRewardsPage } from './RaidRewardsPage';
import { PointSettingsPage } from './points/PointSettingsPage';

function renderWithProviders(ui: React.ReactElement, route = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <Notifications />
        <MemoryRouter initialEntries={[route]}>{ui}</MemoryRouter>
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

const POINTS_ID = 'pt-points';
const TICKETS_ID = 'pt-tickets';

function pointType(id: string, name: string, overrides: Record<string, unknown> = {}) {
  const lower = name.toLowerCase();
  return {
    id,
    name,
    description: `${name} description`,
    commands: { add: `add${lower}`, remove: `remove${lower}`, get: lower, set: `set${lower}`, addActive: `addactive${lower}` },
    passive: { enabled: false, intervalMinutes: 5, allViewers: 0, activeViewers: 0, subscribers: 0 },
    ...overrides,
  };
}

function announcement(overrides: Record<string, unknown> = {}) {
  return {
    id: 'a1',
    revision: '0b5f6f6e-0000-4000-8000-000000000001',
    message: 'Stream moved to **Friday**',
    messageHtml: '<p>Stream moved to <strong>Friday</strong></p>',
    severity: 'Warning',
    startDate: null,
    endDate: '2026-12-20',
    status: 'Active',
    ...overrides,
  };
}

const raidState = {
  settings: {
    enabled: true,
    pointTypeId: POINTS_ID,
    pointsToAward: 100,
    timeWindowMinutes: 10,
    message: 'penguin raid',
    subscriberMessage: '',
    announcementTemplate: 'Raid {target} with {message} for {points} {pointtype}',
    subscriberExtendedTemplate: 'Subs: {submessage}',
    postAnnouncement: true,
    postReminders: true,
  },
  pointTypes: [
    { id: POINTS_ID, name: 'Points' },
    { id: TICKETS_ID, name: 'Tickets' },
  ],
};

describe('CP-4.1 Points & Rewards pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    notifications.clean();
    notifications.cleanQueue();
  });

  it('AnnouncementsPage is restricted to the streamer', async () => {
    mockFetch(() => json([]), ['Editor']);
    renderWithProviders(<AnnouncementsPage />);
    expect(await screen.findByText('Access Restricted')).toBeInTheDocument();
  });

  it('AnnouncementsPage shows Retry before the empty state when loading fails', async () => {
    let fail = true;
    mockFetch((url) => (url.includes('/admin/announcements') ? (fail ? problem(500, 'boom') : json([])) : undefined));
    renderWithProviders(<AnnouncementsPage />);
    const retry = await screen.findByRole('button', { name: /retry/i });
    expect(screen.queryByText('No announcements yet.')).not.toBeInTheDocument();
    fail = false;
    fireEvent.click(retry);
    expect(await screen.findByText('No announcements yet.')).toBeInTheDocument();
  });

  it('AnnouncementsPage edits with the expected revision and stays open on a conflict', async () => {
    let putStatus = 409;
    const spy = mockFetch((url, init) => {
      if (url.includes('/admin/announcements/a1') && init?.method === 'PUT') {
        return putStatus === 409 ? problem(409, 'changed') : json(announcement({ revision: '0b5f6f6e-0000-4000-8000-000000000002' }));
      }
      if (url.includes('/admin/announcements')) return json([announcement()]);
      return undefined;
    });
    renderWithProviders(<AnnouncementsPage />);

    const table = await screen.findByRole('table');
    expect(within(table).getByText('Friday')).toBeInTheDocument();
    expect(within(table).getByText('Always')).toBeInTheDocument();
    expect(within(table).getByText('2026-12-20')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Edit announcement' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText('Message'), { target: { value: 'Updated text' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save Changes' }));

    expect(await screen.findByText('Announcement Changed')).toBeInTheDocument();
    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(bodyOf(findCall(spy, 'PUT', '/admin/announcements/a1'))).toEqual({
      message: 'Updated text',
      severity: 'Warning',
      startDate: null,
      endDate: '2026-12-20',
      expectedRevision: '0b5f6f6e-0000-4000-8000-000000000001',
    });

    putStatus = 200;
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Save Changes' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('AnnouncementsPage keeps editing the created announcement when the form changed mid-save', async () => {
    let finishCreate: (response: Response) => void = () => {};
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/admin/announcements') && init?.method === 'POST') {
        return new Promise<Response>((resolve) => {
          finishCreate = resolve;
        });
      }
      if (url.includes('/admin/announcements/a1') && init?.method === 'PUT') return json(announcement({ revision: '0b5f6f6e-0000-4000-8000-000000000002' }));
      if (url.includes('/admin/announcements')) return json([]);
      return undefined;
    });
    renderWithProviders(<AnnouncementsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Add Announcement' }));
    const dialog = await screen.findByRole('dialog');
    const message = within(dialog).getByLabelText('Message');
    fireEvent.change(message, { target: { value: 'First draft' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add Announcement' }));
    await waitFor(() => expect(findCall(spy, 'POST', '/admin/announcements')).toBeTruthy());
    fireEvent.change(message, { target: { value: 'Second draft' } });

    finishCreate(new Response(JSON.stringify(announcement()), { status: 200, headers: { 'Content-Type': 'application/json' } }));
    const save = await within(dialog).findByRole('button', { name: 'Save Changes' });
    await waitFor(() => expect(save).toBeEnabled());
    fireEvent.click(save);

    await waitFor(() => expect(findCall(spy, 'PUT', '/admin/announcements/a1')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/admin/announcements/a1'))).toMatchObject({ message: 'Second draft', expectedRevision: '0b5f6f6e-0000-4000-8000-000000000001' });
  });

  it('AnnouncementsPage blocks an end date before the start date', async () => {
    mockFetch((url) => (url.includes('/admin/announcements') ? json([]) : undefined));
    renderWithProviders(<AnnouncementsPage />);
    fireEvent.click(await screen.findByRole('button', { name: 'Add Announcement' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText('Message'), { target: { value: 'Hello' } });
    fireEvent.change(within(dialog).getByLabelText('Start date (optional, bot local time)'), { target: { value: '2026-12-10' } });
    fireEvent.change(within(dialog).getByLabelText('End date (optional, bot local time)'), { target: { value: '2026-12-01' } });
    expect(await within(dialog).findByText('End date must be on or after the start date.')).toBeInTheDocument();
  });

  it('RaidRewardsPage preview inserts user text literally', () => {
    const settings = { ...raidState.settings, message: "raid $& $' $1", subscriberMessage: 'sub $&' };
    expect(buildRaidRewardPreview(settings, 'Pts $&')).toBe("Raid SomeStreamer with raid $& $' $1 for 100 Pts $& Subs: sub $&");
  });

  it('RaidRewardsPage saves the edited settings and renders emotes in the preview', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/raid-rewards/preview')) {
        const text = JSON.parse(String(init?.body)).text as string;
        return json([
          { text: text.replace(/ penguin.*/, ' '), emoteUrl: null },
          { text: 'penguin', emoteUrl: 'https://example.test/penguin.png' },
        ]);
      }
      if (url.includes('/admin/raid-rewards') && init?.method === 'PUT') return noContent();
      if (url.includes('/admin/raid-rewards')) return json(raidState);
      return undefined;
    });
    renderWithProviders(<RaidRewardsPage />);

    expect(await screen.findByRole('img', { name: 'penguin' })).toHaveAttribute('src', 'https://example.test/penguin.png');
    const save = screen.getByRole('button', { name: 'Save' });
    expect(save).toBeDisabled();

    fireEvent.click(screen.getByLabelText('Announce raid reward message'));
    expect(screen.getByLabelText('Send reminders after 30 and 60 seconds if the raid has not happened')).toBeDisabled();
    fireEvent.change(screen.getByLabelText('Time Window (minutes)'), { target: { value: '500' } });
    fireEvent.blur(screen.getByLabelText('Time Window (minutes)'));
    await waitFor(() => expect(screen.getByLabelText('Time Window (minutes)')).toHaveValue('120'));

    fireEvent.click(save);
    await waitFor(() => expect(findCall(spy, 'PUT', '/admin/raid-rewards')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/admin/raid-rewards'))).toMatchObject({ postAnnouncement: false, timeWindowMinutes: 120 });
  });

  it('LoyaltyBonusesPage hides disabled features and saves a provider with its point type', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/settings-providers?group=loyalty')) {
        return json([
          { id: 'twitch-events', group: 'loyalty', title: 'Twitch Events', description: 'Subs and cheers', featureKey: 'TwitchEventsBonus', featureEnabled: true },
          { id: 'bonus-tickets', group: 'loyalty', title: 'Bonus Tickets', description: null, featureKey: 'BonusTickets', featureEnabled: false },
        ]);
      }
      if (url.includes('/settings-providers/twitch-events') && init?.method === 'PUT') return noContent();
      if (url.includes('/settings-providers/twitch-events')) {
        return json({
          id: 'twitch-events',
          group: 'loyalty',
          title: 'Twitch Events',
          description: 'Subs and cheers',
          featureKey: 'TwitchEventsBonus',
          featureEnabled: true,
          pointsGameName: 'TwitchEvents',
          pointTypes: [
            { id: POINTS_ID, name: 'Points' },
            { id: TICKETS_ID, name: 'Tickets' },
          ],
          selectedPointTypeId: POINTS_ID,
          sections: [
            {
              title: 'Subscriptions',
              description: null,
              columns: 1,
              fields: [{ key: 'SubPoints', label: 'Points per sub', fieldType: 'Int', helperText: null, min: 0, max: 1000, required: true }],
            },
          ],
          values: { SubPoints: 10 },
        });
      }
      return undefined;
    });
    renderWithProviders(<LoyaltyBonusesPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Configure Twitch Events' }));
    expect(screen.queryByText('Bonus Tickets')).not.toBeInTheDocument();

    const input = await screen.findByLabelText(/Points per sub/);
    fireEvent.change(input, { target: { value: '5000' } });
    fireEvent.blur(input);
    await waitFor(() => expect(screen.getByLabelText(/Points per sub/)).toHaveValue('1000'));

    fireEvent.click(screen.getByRole('button', { name: 'Save Settings' }));
    await waitFor(() => expect(findCall(spy, 'PUT', '/settings-providers/twitch-events')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/settings-providers/twitch-events'))).toEqual({ values: { SubPoints: 1000 }, pointTypeId: POINTS_ID });
  });

  it('PointSettingsPage creates a point type with generated commands and protects the last type', async () => {
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/point-settings/point-types') && init?.method === 'POST') return json(pointType('new', 'Gems'), 201);
      if (url.endsWith('/point-settings/point-types')) return json([pointType(POINTS_ID, 'Points')]);
      return undefined;
    });
    renderWithProviders(<PointSettingsPage />, '/settings/points');

    expect(await screen.findByRole('button', { name: 'Delete Points' })).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: 'Create Point Type' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/^Name/), { target: { value: 'Gems' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Auto-Generate Commands' }));
    expect(within(dialog).getByLabelText(/^Add Active/)).toHaveValue('addactivegems');

    fireEvent.change(within(dialog).getByLabelText(/^Get/), { target: { value: 'points' } });
    expect(await within(dialog).findByText('!points is already used by another point type.')).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText(/^Get/), { target: { value: '!Gems' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create Point Type' }));

    await waitFor(() => expect(findCall(spy, 'POST', '/point-settings/point-types')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'POST', '/point-settings/point-types'))).toEqual({
      name: 'Gems',
      description: '',
      commands: { add: 'addgems', remove: 'removegems', get: 'gems', set: 'setgems', addActive: 'addactivegems' },
    });
  });

  it('PointSettingsPage edits the created point type when the form changed mid-save', async () => {
    let finishCreate: (response: Response) => void = () => {};
    const spy = mockFetch((url, init) => {
      if (url.endsWith('/point-settings/point-types') && init?.method === 'POST') {
        return new Promise<Response>((resolve) => {
          finishCreate = resolve;
        });
      }
      if (url.includes('/point-types/new') && init?.method === 'PUT') return Promise.resolve(new Response(null, { status: 204 }));
      if (url.endsWith('/point-settings/point-types')) return json([pointType(POINTS_ID, 'Points')]);
      return undefined;
    });
    renderWithProviders(<PointSettingsPage />, '/settings/points');

    fireEvent.click(await screen.findByRole('button', { name: 'Create Point Type' }));
    const dialog = await screen.findByRole('dialog');
    const name = within(dialog).getByLabelText(/^Name/);
    fireEvent.change(name, { target: { value: 'Gems' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Auto-Generate Commands' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create Point Type' }));
    await waitFor(() => expect(findCall(spy, 'POST', '/point-settings/point-types')).toBeTruthy());
    fireEvent.change(name, { target: { value: 'Gems 2' } });

    finishCreate(new Response(JSON.stringify(pointType('new', 'Gems')), { status: 201, headers: { 'Content-Type': 'application/json' } }));
    const save = await within(dialog).findByRole('button', { name: 'Save Changes' });
    await waitFor(() => expect(save).toBeEnabled());
    fireEvent.click(save);

    await waitFor(() => expect(findCall(spy, 'PUT', '/point-types/new')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/point-types/new'))).toMatchObject({ name: 'Gems 2' });
  });

  it('PointSettingsPage shows the conflict message when deleting is refused', async () => {
    mockFetch((url, init) => {
      if (url.includes(`/point-types/${TICKETS_ID}`) && init?.method === 'DELETE') return problem(409, 'At least one point type must remain.');
      if (url.endsWith('/point-settings/point-types')) return json([pointType(POINTS_ID, 'Points'), pointType(TICKETS_ID, 'Tickets')]);
      return undefined;
    });
    renderWithProviders(<PointSettingsPage />, '/settings/points');

    fireEvent.click(await screen.findByRole('button', { name: 'Delete Tickets' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete' }));
    expect(await screen.findByText('At least one point type must remain.')).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('PointSettingsPage saves one max bet row without touching the others', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/max-bets/') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/point-settings/max-bets')) {
        return json({
          maximumAllowed: 2147483647,
          entries: [
            { pointTypeId: POINTS_ID, pointTypeName: 'Points', maxBet: 1000 },
            { pointTypeId: TICKETS_ID, pointTypeName: 'Tickets', maxBet: 50 },
          ],
        });
      }
      return undefined;
    });
    renderWithProviders(<PointSettingsPage />, '/settings/points?tab=max-bet');

    const input = await screen.findByLabelText('Max bet for Tickets');
    expect(screen.getByRole('button', { name: 'Save max bet for Points' })).toBeDisabled();
    fireEvent.change(input, { target: { value: '0' } });
    fireEvent.blur(input);
    await waitFor(() => expect(screen.getByLabelText('Max bet for Tickets')).toHaveValue('1'));
    fireEvent.click(screen.getByRole('button', { name: 'Save max bet for Tickets' }));

    await waitFor(() => expect(findCall(spy, 'PUT', `/max-bets/${TICKETS_ID}`)).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', `/max-bets/${TICKETS_ID}`))).toEqual({ maxBet: 1 });
    expect(findCall(spy, 'PUT', `/max-bets/${POINTS_ID}`)).toBeUndefined();
  });

  it('PointSettingsPage shows the stacked passive payout summary', async () => {
    mockFetch((url) =>
      url.endsWith('/point-settings/point-types')
        ? json([
            pointType(POINTS_ID, 'Points', {
              passive: { enabled: true, intervalMinutes: 10, allViewers: 5, activeViewers: 10, subscribers: 20 },
            }),
          ])
        : undefined
    );
    renderWithProviders(<PointSettingsPage />, '/settings/points?tab=passive');

    expect(await screen.findByText('5 (30 / hr)')).toBeInTheDocument();
    expect(screen.getByText('15 (90 / hr)')).toBeInTheDocument();
    expect(screen.getByText('35 (210 / hr)')).toBeInTheDocument();
  });

  it('PointSettingsPage saves a misc point assignment when a new type is chosen', async () => {
    const spy = mockFetch((url, init) => {
      if (url.includes('/misc-assignments/') && init?.method === 'PUT') return noContent();
      if (url.endsWith('/point-settings/misc-assignments')) return json([{ gameName: 'Roll', pointTypeId: POINTS_ID, pointTypeName: 'Points' }]);
      if (url.endsWith('/point-settings/point-types')) return json([pointType(POINTS_ID, 'Points'), pointType(TICKETS_ID, 'Tickets')]);
      return undefined;
    });
    renderWithProviders(<PointSettingsPage />, '/settings/points?tab=misc');

    const [select] = await screen.findAllByLabelText('Point type for Roll', { selector: 'input' });
    await waitFor(() => expect(select).toHaveValue('Points'));
    fireEvent.change(select, { target: { value: 'Tick' } });
    fireEvent.click(await screen.findByRole('option', { name: 'Tickets', hidden: true }));

    await waitFor(() => expect(findCall(spy, 'PUT', '/misc-assignments/Roll')).toBeTruthy());
    expect(bodyOf(findCall(spy, 'PUT', '/misc-assignments/Roll'))).toEqual({ pointTypeId: TICKETS_ID });
  });
});
