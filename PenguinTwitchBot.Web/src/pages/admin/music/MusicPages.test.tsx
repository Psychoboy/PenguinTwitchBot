import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { MusicManagerPage } from './MusicManagerPage';
import { MusicPlayerPage } from './MusicPlayerPage';
import { ViewPlaylistPage } from './ViewPlaylistPage';

vi.mock('../../../realtime/useYtHub', () => ({
  useYtHub: () => {},
}));

function renderPage(ui: React.ReactElement, initialPath: string) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter initialEntries={[initialPath]}>{ui}</MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

function bootstrapResponse(roles: string[]) {
  return new Response(
    JSON.stringify({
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
    }),
    { status: 200, headers: { 'Content-Type': 'application/json' } }
  );
}

describe('Admin Music Pages', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders MusicManagerPage queue and playlists for Streamer', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(bootstrapResponse(['Streamer']));
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            currentSong: { songId: 'abc12345678', title: 'Synthwave Anthem', duration: '3:45', requestedBy: 'Viewer1' },
            isCurrentSongInBackupPlaylist: true,
            songRequests: [{ songId: 'def12345678', title: 'Next Track', duration: '4:10', requestedBy: 'Viewer2' }],
            recentlyPlayed: [
              {
                songId: 'rec12345678',
                title: 'Recent Hit',
                duration: '3:20',
                requestedBy: 'Viewer3',
                isInBackupPlaylist: false,
              },
            ],
            playlists: [{ id: 'pl-1', name: 'Main Mix', songCount: 12 }],
            defaultPlaylistId: 'pl-1',
            additionalPlaylistIds: [],
            currentPlaylist: {
              id: 'pl-1',
              name: 'Multi Playlist',
              songs: [{ songId: 'act12345678', title: 'Active Song', duration: '2:55', requestedBy: null }],
            },
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderPage(<MusicManagerPage />, '/music');
    await waitFor(() => {
      expect(screen.getByText('Music Manager')).toBeInTheDocument();
      expect(screen.getByText('Synthwave Anthem')).toBeInTheDocument();
      expect(screen.getByText('Already in Playlist')).toBeInTheDocument();
      expect(screen.getByText('Next Track')).toBeInTheDocument();
      expect(screen.getByText('Recent Hit')).toBeInTheDocument();
      expect(screen.getByText('Main Mix')).toBeInTheDocument();
      expect(screen.getByText('Active Song')).toBeInTheDocument();
    });
  });

  it('blocks non-admin viewers from MusicPlayerPage', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(() => Promise.resolve(bootstrapResponse(['Viewer'])));

    renderPage(<MusicPlayerPage />, '/musicplayer');
    await waitFor(() => {
      expect(screen.getByText('Streamer Access Only')).toBeInTheDocument();
    });
  });

  it('renders ViewPlaylistPage songs', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/app/bootstrap')) {
        return Promise.resolve(bootstrapResponse(['Editor']));
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            id: '11111111-1111-1111-1111-111111111111',
            name: 'Chill Vibes',
            songs: [{ songId: 'xyz12345678', title: 'Lofi Beats', duration: '2:30', requestedBy: null }],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } }
        )
      );
    });

    renderPage(
      <Routes>
        <Route path="/viewplaylist/:id" element={<ViewPlaylistPage />} />
      </Routes>,
      '/viewplaylist/11111111-1111-1111-1111-111111111111'
    );

    await waitFor(() => {
      expect(screen.getByText(/Chill Vibes/)).toBeInTheDocument();
      expect(screen.getByText('Lofi Beats')).toBeInTheDocument();
    });
  });
});
