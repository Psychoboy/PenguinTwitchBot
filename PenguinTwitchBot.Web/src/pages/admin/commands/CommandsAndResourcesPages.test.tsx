import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ActionHistoryPage } from '../actions/ActionHistoryPage';
import { CountersPage } from '../actions/CountersPage';
import { AliasesPage } from './AliasesPage';
import { DefaultCommandsPage } from './DefaultCommandsPage';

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
});
