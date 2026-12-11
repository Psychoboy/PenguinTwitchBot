import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AppUpdateBanner } from './AppUpdateBanner';

function mockBootstrap(frontendBuildId: string) {
  vi.spyOn(globalThis, 'fetch').mockResolvedValue(
    new Response(
      JSON.stringify({
        applicationTitle: 'Test Bot',
        streamOnline: false,
        twitchServiceStatus: 'Connected',
        sessionRevoked: false,
        currentVersion: '1.0.0',
        frontendBuildId,
        upgradeAvailable: false,
        supportLinks: { gitHubUrl: 'https://example.com', starCitizenReferralUrl: 'https://example.com' },
        user: { isAuthenticated: false, userId: null, username: null, avatarUrl: null, roles: [] },
        features: {},
        themePreference: { themeId: 'default', isDarkMode: true },
      }),
      { status: 200, headers: { 'Content-Type': 'application/json' } }
    )
  );
}

function setLoadedBuildId(id: string) {
  const meta = document.createElement('meta');
  meta.name = 'ptb-build-id';
  meta.content = id;
  document.head.appendChild(meta);
}

function renderBanner() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <AppUpdateBanner />
      </MantineProvider>
    </QueryClientProvider>
  );
}

describe('AppUpdateBanner', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    document.head.querySelectorAll('meta[name="ptb-build-id"]').forEach((m) => m.remove());
  });

  it('shows a reload prompt when the server build differs from the loaded build', async () => {
    setLoadedBuildId('old-build');
    mockBootstrap('new-build');
    renderBanner();
    expect(await screen.findByRole('button', { name: 'Reload' })).toBeInTheDocument();
  });

  it('stays hidden when the builds match or the page has no build id', async () => {
    setLoadedBuildId('same-build');
    mockBootstrap('same-build');
    const { unmount } = renderBanner();
    await waitFor(() => expect(globalThis.fetch).toHaveBeenCalled());
    expect(screen.queryByText('App updated')).not.toBeInTheDocument();
    unmount();

    document.head.querySelectorAll('meta[name="ptb-build-id"]').forEach((m) => m.remove());
    vi.restoreAllMocks();
    mockBootstrap('new-build');
    renderBanner();
    await new Promise((r) => setTimeout(r, 50));
    expect(screen.queryByText('App updated')).not.toBeInTheDocument();
  });
});
