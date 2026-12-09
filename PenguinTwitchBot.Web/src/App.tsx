import { lazy, Suspense } from 'react';
import { Center, Loader } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { SignalRProvider } from './realtime/SignalRProvider';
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

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <PtbThemeProvider>
        <SignalRProvider>
          <BrowserRouter>
            <Suspense fallback={<PageLoader />}>
              <Routes>
                <Route element={<AppShellLayout />}>
                  <Route path="/commands" element={<CommandsPage />} />
                  <Route path="/acommands" element={<AudioCommandsPage />} />
                  <Route path="/quotes" element={<QuotesPage />} />
                  <Route path="/leaderboards" element={<LeaderboardsPage />} />
                  <Route path="/songrequests" element={<SongRequestsPage />} />
                  <Route path="/giveaway" element={<GiveawayPage />} />
                  <Route path="/play" element={<LiveGamesPage />} />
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
