import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import type { ReactElement } from 'react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ActionHistoryPage } from './actions/ActionHistoryPage';
import { CountersPage } from './actions/CountersPage';
import { TimersPage } from './actions/TimersPage';
import { ExternalCommandsPage } from './commands/ExternalCommandsPage';
import { CreditsPage } from './overlay/CreditsPage';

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

const credits = (isBuiltIn: boolean) => ({
  overlayKey: 'key',
  retentionDays: 30,
  profiles: [{ id: 'p1', name: 'Main', themeId: 't1', isDefault: true, config: { sections: [] } }],
  themes: [{ id: 't1', name: 'Classic', description: null, isBuiltIn, config: { headerColor: '#123456' } }],
  sessions: [],
});

function setup(page: ReactElement, responses: Record<string, unknown>) {
  const writes: string[] = [];
  vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = (typeof input === 'string' ? input : input.toString()).split('?')[0];
    const method = init?.method ?? 'GET';
    if (method !== 'GET') {
      writes.push(`${method} ${url}`);
      return Promise.resolve(new Response(null, { status: 204 }));
    }
    if (url.includes('/app/bootstrap')) return Promise.resolve(json(bootstrap));
    const match = Object.keys(responses).find((path) => url.endsWith(path));
    return Promise.resolve(json(match ? responses[match] : []));
  });
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MantineProvider>
        <MemoryRouter>{page}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
  return writes;
}

async function cancelThenConfirm(writes: string[], open: () => Promise<void> | void, confirmLabel: string, expected: string) {
  await open();
  fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Cancel' }));
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(writes).toEqual([]);

  await open();
  fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: confirmLabel }));
  await waitFor(() => expect(writes).toEqual([expected]));
}

const click = (name: string | RegExp) => async () => void fireEvent.click(await screen.findByRole('button', { name }));

describe('delete and reset confirmations', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('external command', async () => {
    const writes = setup(<ExternalCommandsPage />, {
      '/commands/external': [{ id: 'x1', commandName: 'uptime', category: '', description: '', minimumRank: 'Viewer', specificRanks: [], specificUserOnly: null, specificUsersOnly: [], cost: 0, pointTypeId: null, userCooldown: 0, userCooldownMax: 0, globalCooldown: 0, globalCooldownMax: 0, disabled: false }],
    });
    await cancelThenConfirm(writes, click('Delete uptime'), 'Delete', 'DELETE /api/v1/admin/commands/external/x1');
  });

  it('timer group', async () => {
    const writes = setup(<TimersPage />, {
      '/action-resources/timers': [{ id: 'g1', name: 'Socials', active: true, repeat: true, onlineOnly: true, intervalMinimumSeconds: 600, intervalMaximumSeconds: 900, minimumMessages: 5, shuffle: false, lastRunUtc: '2026-01-01T00:00:00Z', nextRunUtc: '2026-01-01T00:10:00Z' }],
    });
    fireEvent.click((await screen.findAllByText('Socials'))[0]);
    await cancelThenConfirm(writes, click(/^Delete/), 'Delete', 'DELETE /api/v1/admin/action-resources/timers/g1');
  });

  it('action history', async () => {
    const writes = setup(<ActionHistoryPage />, { '/action-resources/history': { totalCount: 0, maxLogs: 1000, items: [] } });
    await cancelThenConfirm(writes, click('Clear History'), 'Clear All', 'DELETE /api/v1/admin/action-resources/history');
  });

  it('counter reset', async () => {
    const writes = setup(<CountersPage />, {
      '/action-resources/counters': [{ id: 'cnt1', counterName: 'deaths', displayName: 'Deaths', amount: 42, initialValue: 0, step: 1 }],
    });
    await cancelThenConfirm(writes, click('Reset deaths'), 'Reset', 'PUT /api/v1/admin/action-resources/counters/cnt1');
  });

  it('credits theme', async () => {
    const writes = setup(<CreditsPage />, { '/credits/state': credits(false) });
    fireEvent.click(await screen.findByRole('tab', { name: /themes & styling/i }));
    const panel = await screen.findByRole('tabpanel', { name: /themes & styling/i });
    await cancelThenConfirm(writes, () => void fireEvent.click(within(panel).getByRole('button', { name: 'Delete' })), 'Delete', 'DELETE /api/v1/overlay/credits/themes/t1');
  });

  it('credits built-in theme reset', async () => {
    const writes = setup(<CreditsPage />, { '/credits/state': credits(true) });
    fireEvent.click(await screen.findByRole('tab', { name: /themes & styling/i }));
    await cancelThenConfirm(writes, click('Reset Default'), 'Reset', 'POST /api/v1/overlay/credits/themes/t1/reset');
  });
});
