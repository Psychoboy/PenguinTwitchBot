import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { LeaderboardsPage, TopSubscribersCard } from './LeaderboardsPage';

describe('LeaderboardsPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders leaderboard widgets and shows Edit Leaderboards for Streamer role', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: false,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: '1', username: 'StreamerUser', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/leaderboards/layout')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              widgets: [
                { id: '00000000-0000-0000-0000-000000000001', type: 'loudest', title: 'Top Chatters', pointTypeId: null },
                { id: '00000000-0000-0000-0000-000000000002', type: 'top-subscribers', title: 'Top Subs', pointTypeId: null },
              ],
              pointTypes: [],
              catalog: [
                { type: 'loudest', displayName: 'Loudest', description: 'Most messages', supportsTitle: true, supportsPointType: false },
                { type: 'top-subscribers', displayName: 'Top Subscribers', description: 'Sub months', supportsTitle: true, supportsPointType: false },
              ],
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/leaderboards/entries')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              items: [{ rank: 1, name: 'ChatterOne', amount: 1234, displayAmount: '1,234' }],
              totalCount: 1,
              page: 1,
              pageSize: 10,
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/leaderboards/subscribers')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              items: [{ rank: 1, displayName: 'LoyalSub', tier: '1000', totalMonths: 24, consecutiveMonths: 12 }],
              metric: 'total',
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      return Promise.resolve(new Response('{}', { status: 404 }));
    });

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <LeaderboardsPage />
        </MantineProvider>
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText('ChatterOne')).toBeInTheDocument();
      expect(screen.getByText('LoyalSub')).toBeInTheDocument();
    });

    expect(screen.getByRole('button', { name: /edit leaderboards/i })).toBeInTheDocument();
    expect(screen.getByText('1-1 of 1')).toBeInTheDocument();
  });

  it('shows a loading skeleton on the subscribers board like the other boards', () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(() => new Promise<Response>(() => {}));
    const { container } = render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <MantineProvider>
          <TopSubscribersCard title="Top Subscribers" mode="total" />
        </MantineProvider>
      </QueryClientProvider>
    );
    expect(container.querySelectorAll('.mantine-Skeleton-root').length).toBeGreaterThan(0);
  });
});
