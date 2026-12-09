import { lazy, Suspense, useEffect } from 'react';
import { Center, Loader } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { SignalRProvider, useSignalR } from './realtime/SignalRProvider';
import { AppShellLayout } from './shell/AppShellLayout';
import { PtbThemeProvider } from './theme/ThemeProvider';

const CommandsPage = lazy(() =>
  import('./pages/viewer/CommandsPage').then((m) => ({ default: m.CommandsPage }))
);
const AudioCommandsPage = lazy(() =>
  import('./pages/viewer/AudioCommandsPage').then((m) => ({ default: m.AudioCommandsPage }))
);
const QuotesPage = lazy(() =>
  import('./pages/viewer/QuotesPage').then((m) => ({ default: m.QuotesPage }))
);
const LeaderboardsPage = lazy(() =>
  import('./pages/viewer/LeaderboardsPage').then((m) => ({ default: m.LeaderboardsPage }))
);
const SongRequestsPage = lazy(() =>
  import('./pages/viewer/SongRequestsPage').then((m) => ({ default: m.SongRequestsPage }))
);
const GiveawayPage = lazy(() =>
  import('./pages/viewer/GiveawayPage').then((m) => ({ default: m.GiveawayPage }))
);
const LiveGamesPage = lazy(() =>
  import('./pages/viewer/LiveGamesPage').then((m) => ({ default: m.LiveGamesPage }))
);
const FishingLeaderboardPage = lazy(() =>
  import('./pages/fishing/FishingLeaderboardPage').then((m) => ({ default: m.FishingLeaderboardPage }))
);
const FishingTournamentsPage = lazy(() =>
  import('./pages/fishing/FishingTournamentsPage').then((m) => ({ default: m.FishingTournamentsPage }))
);
const FishingHelpPage = lazy(() =>
  import('./pages/fishing/FishingHelpPage').then((m) => ({ default: m.FishingHelpPage }))
);
const FishingShopPage = lazy(() =>
  import('./pages/fishing/FishingShopPage').then((m) => ({ default: m.FishingShopPage }))
);
const FishingInventoryPage = lazy(() =>
  import('./pages/fishing/FishingInventoryPage').then((m) => ({ default: m.FishingInventoryPage }))
);
const MusicManagerPage = lazy(() =>
  import('./pages/admin/music/MusicManagerPage').then((m) => ({ default: m.MusicManagerPage }))
);
const ViewPlaylistPage = lazy(() =>
  import('./pages/admin/music/ViewPlaylistPage').then((m) => ({ default: m.ViewPlaylistPage }))
);
const MusicPlayerPage = lazy(() =>
  import('./pages/admin/music/MusicPlayerPage').then((m) => ({ default: m.MusicPlayerPage }))
);

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      retry: 1,
    },
  },
});

function PageLoader() {
  return (
    <Center py="xl">
      <Loader />
    </Center>
  );
}

function PresenceReporter() {
  const location = useLocation();
  const { status, reportLocation } = useSignalR();

  useEffect(() => {
    if (status === 'connected') {
      reportLocation(`${location.pathname}${location.search}`);
    }
  }, [status, location.pathname, location.search, reportLocation]);

  return null;
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <PtbThemeProvider>
        <SignalRProvider>
          <BrowserRouter>
            <PresenceReporter />
            <Suspense fallback={<PageLoader />}>
              <Routes>
                <Route path="/musicplayer" element={<MusicPlayerPage />} />
                <Route element={<AppShellLayout />}>
                  <Route path="/commands" element={<CommandsPage />} />
                  <Route path="/acommands" element={<AudioCommandsPage />} />
                  <Route path="/quotes" element={<QuotesPage />} />
                  <Route path="/leaderboards" element={<LeaderboardsPage />} />
                  <Route path="/songrequests" element={<SongRequestsPage />} />
                  <Route path="/giveaway" element={<GiveawayPage />} />
                  <Route path="/play" element={<LiveGamesPage />} />
                  <Route path="/fishing/leaderboard" element={<FishingLeaderboardPage />} />
                  <Route path="/fishing/tournaments" element={<FishingTournamentsPage />} />
                  <Route path="/fishing/help" element={<FishingHelpPage />} />
                  <Route path="/fishing/shop" element={<FishingShopPage />} />
                  <Route path="/fishing/inventory" element={<FishingInventoryPage />} />
                  <Route path="/music" element={<MusicManagerPage />} />
                  <Route path="/playlists" element={<MusicManagerPage />} />
                  <Route path="/bannedsongs" element={<MusicManagerPage />} />
                  <Route path="/songcooldowns" element={<MusicManagerPage />} />
                  <Route path="/viewplaylist/:id" element={<ViewPlaylistPage />} />
                  <Route path="*" element={<Navigate to="/commands" replace />} />
                </Route>
              </Routes>
            </Suspense>
          </BrowserRouter>
        </SignalRProvider>
      </PtbThemeProvider>
    </QueryClientProvider>
  );
}
