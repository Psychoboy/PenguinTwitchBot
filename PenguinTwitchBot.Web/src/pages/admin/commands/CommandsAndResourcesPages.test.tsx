import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ActionHistoryPage } from '../actions/ActionHistoryPage';
import { CountersPage } from '../actions/CountersPage';
import { GlobalVariablesPage } from '../actions/GlobalVariablesPage';
import { AliasesPage } from './AliasesPage';
import { DefaultCommandsPage } from './DefaultCommandsPage';

function renderWithProviders(ui: React.ReactElement, path = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter initialEntries={[path]}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function bootstrapJson() {
  return new Response(
    JSON.stringify({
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
    }),
    { status: 200, headers: { 'Content-Type': 'application/json' } }
  );
}

describe('CP-3.1 Commands & Action Resources Pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders DefaultCommandsPage and AliasesPage', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      if (url.includes('/point-types')) return Promise.resolve(new Response(JSON.stringify([]), { status: 200 }));
      if (url.includes('/aliases')) {
        return Promise.resolve(new Response(JSON.stringify([{ id: 'a1', aliasName: 'sr', commandName: 'songrequest' }]), { status: 200 }));
      }
      return Promise.resolve(
        new Response(
          JSON.stringify([
            {
              id: 'c1',
              commandName: 'quote',
              customCommandName: 'quote',
              moduleName: 'Quote',
              category: 'Fun',
              description: 'Show a quote',
              minimumRank: 'Viewer',
              cost: 0,
              userCooldown: 5,
              globalCooldown: 0,
              disabled: false,
              disabledByFeature: false,
              sayCooldown: true,
              sayRankRequirement: false,
              excludeFromUi: false,
            },
          ]),
          { status: 200 }
        )
      );
    });

    const { unmount } = renderWithProviders(<DefaultCommandsPage />);
    await waitFor(() => {
      expect(screen.getByText('Default Commands')).toBeInTheDocument();
      expect(screen.getAllByText('!quote').length).toBeGreaterThan(0);
    });
    unmount();

    renderWithProviders(<AliasesPage />);
    await waitFor(() => {
      expect(screen.getByText('Command Aliases')).toBeInTheDocument();
      expect(screen.getByText('!sr')).toBeInTheDocument();
    });
  });

  it('opens records linked from Quick Jump', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      const ok = (body: unknown) => Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      if (url.includes('/aliases')) return ok([{ id: 'a1', aliasName: 'sr', commandName: 'songrequest' }]);
      if (url.endsWith('/action-resources/variables')) return ok([{ id: 'v1', name: 'chill_mode', value: 'on' }]);
      if (url.endsWith('/action-resources/counters')) {
        return ok([{ id: 'cnt1', counterName: 'deaths', displayName: 'Deaths', amount: 3, initialValue: 0, step: 1, min: null, max: null }]);
      }
      return ok([]);
    });

    const aliases = renderWithProviders(<AliasesPage />, '/commands/aliases?aliasId=a1');
    expect(await screen.findByDisplayValue('songrequest')).toBeInTheDocument();
    aliases.unmount();

    const variables = renderWithProviders(<GlobalVariablesPage />, '/actions/globalvariables?variableId=v1');
    expect(await screen.findByText('Edit Global Variable')).toBeInTheDocument();
    expect(screen.getByDisplayValue('chill_mode')).toBeInTheDocument();
    variables.unmount();

    renderWithProviders(<CountersPage />, '/actions/counters?counterId=cnt1');
    expect(await screen.findByText('Edit Counter')).toBeInTheDocument();
  });

  it('renders CountersPage and ActionHistoryPage', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
      if (url.includes('/history')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              totalCount: 1,
              maxLogs: 1000,
              items: [
                {
                  id: 'l1',
                  actionName: 'Welcome Alert',
                  queueName: 'Default',
                  state: 'Completed',
                  enqueuedAtUtc: new Date().toISOString(),
                },
              ],
            }),
            { status: 200 }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify([{ id: 'cnt1', counterName: 'deaths', displayName: 'Deaths', amount: 42, initialValue: 0, step: 1 }]),
          { status: 200 }
        )
      );
    });

    const { unmount } = renderWithProviders(<CountersPage />);
    await waitFor(() => {
      expect(screen.getByText('Counters')).toBeInTheDocument();
      expect(screen.getByText('deaths')).toBeInTheDocument();
    });
    unmount();

    renderWithProviders(<ActionHistoryPage />);
    await waitFor(() => {
      expect(screen.getByText('Action History')).toBeInTheDocument();
      expect(screen.getByText('Welcome Alert')).toBeInTheDocument();
    });
  });

  describe('CountersPage chat command option', () => {
    const counterRow = { id: 'cnt1', counterName: 'deaths', displayName: 'Deaths', amount: 42, initialValue: 0, step: 1 };

    function mockCounterApi(linked: unknown) {
      const calls: { url: string; method: string; body: unknown }[] = [];
      vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
        const url = typeof input === 'string' ? input : input.toString();
        const method = init?.method ?? 'GET';
        calls.push({ url, method, body: init?.body ? JSON.parse(init.body as string) : undefined });
        if (url.includes('/api/v1/app/bootstrap')) return Promise.resolve(bootstrapJson());
        if (url.endsWith('/counters/cnt1/command') && method === 'GET') {
          return Promise.resolve(linked ? new Response(JSON.stringify(linked), { status: 200 }) : new Response(null, { status: 204 }));
        }
        if (method !== 'GET') return Promise.resolve(new Response(null, { status: 204 }));
        return Promise.resolve(new Response(JSON.stringify([counterRow]), { status: 200 }));
      });
      return calls;
    }

    it('creates a counter with a chat command by default, using the counter name', async () => {
      const calls = mockCounterApi(null);
      renderWithProviders(<CountersPage />);
      fireEvent.click(await screen.findByRole('button', { name: 'New Counter' }));
      fireEvent.change(await screen.findByLabelText(/Counter Name/), { target: { value: 'Wins' } });
      expect(screen.getByLabelText('Create chat command, action & subactions')).toBeChecked();
      expect(screen.getByLabelText('Command Name')).toHaveValue('wins');
      fireEvent.click(screen.getByRole('button', { name: 'Save' }));

      await waitFor(() => {
        const post = calls.find((c) => c.method === 'POST' && c.url.endsWith('/counters'));
        expect(post?.body).toMatchObject({
          counterName: 'Wins',
          command: { commandName: 'wins', minimumRank: 'Viewer', userCooldown: 5, globalCooldown: 0, group: 'Counters' },
        });
      });
    });

    it('blocks a command name with spaces', async () => {
      const calls = mockCounterApi(null);
      renderWithProviders(<CountersPage />);
      fireEvent.click(await screen.findByRole('button', { name: 'New Counter' }));
      fireEvent.change(await screen.findByLabelText(/Counter Name/), { target: { value: 'wins' } });
      fireEvent.change(screen.getByLabelText('Command Name'), { target: { value: 'two words' } });

      expect(await screen.findByText('Command name cannot contain spaces.')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled();
      expect(calls.some((c) => c.method === 'POST')).toBe(false);
    });

    it('generates a command for an existing counter when toggled on', async () => {
      const calls = mockCounterApi(null);
      renderWithProviders(<CountersPage />);
      fireEvent.click(await screen.findByRole('button', { name: 'Edit deaths' }));
      const toggle = await screen.findByLabelText('Generate chat command & action for this counter');
      expect(toggle).not.toBeChecked();
      fireEvent.click(toggle);
      fireEvent.click(screen.getByRole('button', { name: 'Save' }));

      await waitFor(() => {
        expect(calls.some((c) => c.method === 'PUT' && c.url.endsWith('/counters/cnt1'))).toBe(true);
        const post = calls.find((c) => c.method === 'POST' && c.url.endsWith('/counters/cnt1/command'));
        expect(post?.body).toMatchObject({ commandName: 'deaths' });
      });
    });

    it('shows the linked command instead of the toggle when one exists', async () => {
      mockCounterApi({ id: 'cmd1', commandName: 'deaths', minimumRank: 'Moderator', userCooldown: 7 });
      renderWithProviders(<CountersPage />);
      fireEvent.click(await screen.findByRole('button', { name: 'Edit deaths' }));

      expect(await screen.findByText('!deaths')).toBeInTheDocument();
      expect(screen.queryByLabelText('Generate chat command & action for this counter')).not.toBeInTheDocument();
    });
  });
});
