import { lazy, Suspense } from 'react';
import { Center, Loader } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { SignalRProvider } from './realtime/SignalRProvider';
import { AppShellLayout } from './shell/AppShellLayout';
import { PtbThemeProvider } from './theme/ThemeProvider';

const PreviewSandboxPage = lazy(() =>
  import('./pages/preview/PreviewSandboxPage').then((m) => ({ default: m.PreviewSandboxPage }))
);
const PreviewCommandsPage = lazy(() =>
  import('./pages/preview/PreviewCommandsPage').then((m) => ({ default: m.PreviewCommandsPage }))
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
                  <Route path="/preview" element={<PreviewSandboxPage />} />
                  <Route path="/preview/commands" element={<PreviewCommandsPage />} />
                  <Route path="*" element={<Navigate to="/preview" replace />} />
                </Route>
              </Routes>
            </Suspense>
          </BrowserRouter>
        </SignalRProvider>
      </PtbThemeProvider>
    </QueryClientProvider>
  );
}
