import { MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { AdminNavSection } from './AdminNavSection';

interface NavRoles {
  isStreamer: boolean;
  isEditorOrStreamer: boolean;
  isModeratorOrStreamer: boolean;
}

const STREAMER: NavRoles = { isStreamer: true, isEditorOrStreamer: true, isModeratorOrStreamer: true };

function renderNav(path: string, isFeatureEnabled: (key: string) => boolean = () => true, roles: NavRoles = STREAMER) {
  const queryClient = new QueryClient();
  return render(
    <QueryClientProvider client={queryClient}>
      <MantineProvider>
        <MemoryRouter initialEntries={[path]}>
          <AdminNavSection {...roles} isFeatureEnabled={isFeatureEnabled} />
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

  it('gives moderators the CP-3.7B viewer tools without editor pages', async () => {
    renderNav('/home', () => true, { isStreamer: false, isEditorOrStreamer: false, isModeratorOrStreamer: true });

    fireEvent.click(screen.getByRole('button', { name: 'Moderator' }));
    expect(await screen.findByRole('link', { name: 'Viewers' })).toHaveAttribute('href', '/community/viewers');
    expect(screen.getByRole('link', { name: 'Known Bots' })).toHaveAttribute('href', '/community/known-bots');
    expect(screen.getByRole('link', { name: 'Connected Viewers' })).toHaveAttribute('href', '/community/connected-viewers');
    expect(screen.getByRole('link', { name: 'Manage Quotes' })).toHaveAttribute('href', '/community/quotes');
    expect(screen.queryByRole('link', { name: 'Subscribers' })).not.toBeInTheDocument();
  });

  it('hides moderator-only community links from editors', async () => {
    renderNav('/community/subscribers', () => true, { isStreamer: false, isEditorOrStreamer: true, isModeratorOrStreamer: false });

    expect(await screen.findByRole('link', { name: 'Subscribers' })).toHaveAttribute('href', '/community/subscribers');
    expect(screen.getByRole('link', { name: 'Manage Quotes' })).toHaveAttribute('href', '/community/quotes');
    expect(screen.queryByRole('link', { name: 'Viewers' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Known Bots' })).not.toBeInTheDocument();
  });
});
