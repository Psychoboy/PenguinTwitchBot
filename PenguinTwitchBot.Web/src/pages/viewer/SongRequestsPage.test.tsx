import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SongRequestsPage } from './SongRequestsPage';

vi.mock('@microsoft/signalr', () => {
  class MockConnection {
    on = vi.fn();
    off = vi.fn();
    onreconnected = vi.fn();
    start = vi.fn().mockResolvedValue(undefined);
    stop = vi.fn().mockResolvedValue(undefined);
  }
  class MockBuilder {
    withUrl() { return this; }
    withAutomaticReconnect() { return this; }
    configureLogging() { return this; }
    build() { return new MockConnection(); }
  }
  return {
    HubConnectionBuilder: MockBuilder,
    LogLevel: { Warning: 3 },
  };
});

describe('SongRequestsPage', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders now playing, queue, recently played, and top requested songs', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              applicationTitle: 'Test Bot',
              streamOnline: true,
              twitchServiceStatus: 'Connected',
              sessionRevoked: false,
              currentVersion: '1.0.0',
              upgradeAvailable: false,
              supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
              user: { isAuthenticated: true, userId: '1', username: 'Mod', roles: ['Streamer'] },
              features: {},
              themePreference: { themeId: 'default', isDarkMode: true },
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      if (url.includes('/api/v1/song-requests/top')) {
        return Promise.resolve(
          new Response(
            JSON.stringify({
              items: [{ ranking: 1, songId: 'abc', title: 'Top Hit', duration: '3:30', requestedCount: 15 }],
              totalCount: 1,
              page: 1,
              pageSize: 10,
              months: 3,
            }),
            { status: 200, headers: { 'Content-Type': 'application/json' } }
          )
        );
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            currentSong: { songId: 'now1', title: 'Live Track', duration: '4:00', requestedBy: 'ViewerA' },
            queue: [{ songId: 'q1', title: 'Queued Track', duration: '2:45', requestedBy: 'ViewerB' }],
            recentlyPlayed: [{ songId: 'r1', title: 'Old Track', duration: '3:10', requestedBy: 'ViewerC' }],
            songRequestCommandName: 'sr',
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <MemoryRouter>
        <QueryClientProvider client={queryClient}>
          <MantineProvider>
            <SongRequestsPage />
          </MantineProvider>
        </QueryClientProvider>
      </MemoryRouter>
    );

    await waitFor(() => {
      expect(screen.getByText('Live Track')).toBeInTheDocument();
      expect(screen.getByText('Queued Track')).toBeInTheDocument();
      expect(screen.getByText('Old Track')).toBeInTheDocument();
      expect(screen.getByText('Top Hit')).toBeInTheDocument();
    });
  });
});
