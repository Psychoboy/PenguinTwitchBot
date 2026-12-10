import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { AdminNavSection } from './AdminNavSection';

function renderNav(path: string, isFeatureEnabled: (key: string) => boolean = () => true) {
  const queryClient = new QueryClient();
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter initialEntries={[path]}>
          <AdminNavSection isStreamer isEditorOrStreamer isModeratorOrStreamer isFeatureEnabled={isFeatureEnabled} />
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>,
  );
}

describe('AdminNavSection', () => {
  it('keeps fishing administration outside the overlay games menu', async () => {
    const queryClient = new QueryClient();
    render(
      <QueryClientProvider client={queryClient}>
        <MantineProvider>
          <MemoryRouter initialEntries={['/fishing/admin']}>
            <AdminNavSection
              isStreamer
              isEditorOrStreamer
              isModeratorOrStreamer
              isFeatureEnabled={() => true}
            />
          </MemoryRouter>
        </MantineProvider>
      </QueryClientProvider>,
    );

    expect(screen.getByRole('link', { name: 'Manage Fish & Shop' })).toHaveAttribute('href', '/fishing/admin');
    fireEvent.click(screen.getByRole('button', { name: 'Games' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Overlay Games' }));
    expect(await screen.findByRole('link', { name: 'Parachute Drop' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Fishing' })).not.toBeInTheDocument();
  });

  it('routes CP-3.7 community pages through the SPA', async () => {
    renderNav('/blacklist');

    expect(await screen.findByRole('link', { name: 'Blacklist' })).toHaveAttribute('href', '/blacklist');
    expect(screen.getByRole('link', { name: 'Auto Shoutouts' })).toHaveAttribute('href', '/community/auto-shoutouts');
  });

  it('opens configuration for channel points and hides voices when TTS is disabled', async () => {
    renderNav('/settings/channel-points', (key) => key !== 'TTS');

    expect(await screen.findByRole('link', { name: 'Channel Points' })).toHaveAttribute('href', '/settings/channel-points');
    expect(screen.queryByRole('link', { name: 'Voices' })).not.toBeInTheDocument();
  });
});
