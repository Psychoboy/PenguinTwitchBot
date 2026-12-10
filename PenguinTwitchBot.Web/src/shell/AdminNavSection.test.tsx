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

  it('opens configuration for CP-4.1 point pages and keeps announcements streamer-only', async () => {
    renderNav('/settings/points');

    expect(await screen.findByRole('link', { name: 'Point Settings' })).toHaveAttribute('href', '/settings/points');
    expect(screen.getByRole('link', { name: 'Loyalty Bonuses' })).toHaveAttribute('href', '/settings/loyalty-bonuses');
    expect(screen.getByRole('link', { name: 'Raid Rewards' })).toHaveAttribute('href', '/settings/raidrewards');
    fireEvent.click(screen.getByRole('button', { name: 'Settings' }));
    expect(await screen.findByRole('link', { name: 'Announcements' })).toHaveAttribute('href', '/settings/announcements');
  });

  it('hides streamer-only configuration pages from editors', async () => {
    renderNav('/settings/points', () => true, { isStreamer: false, isEditorOrStreamer: true, isModeratorOrStreamer: false });

    expect(await screen.findByRole('link', { name: 'Point Settings' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'OBS Connections' })).toHaveAttribute('href', '/obs/connections');
    expect(screen.queryByRole('link', { name: 'Announcements' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Websocket Queues' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Backups' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Bot Authentication' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Integrations' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Bot Settings' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Themes' })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Tools' }));
    expect(await screen.findByRole('link', { name: 'Updates & Logs' })).toHaveAttribute('href', '/settings/updates');
  });

  it('opens configuration for CP-4.1 account pages', async () => {
    renderNav('/settings/integrations');

    expect(await screen.findByRole('link', { name: 'Integrations' })).toHaveAttribute('href', '/settings/integrations');
    expect(screen.getByRole('link', { name: 'Bot Authentication' })).toHaveAttribute('href', '/settings/bot-auth');
  });

  it('opens configuration for CP-4.1 app and theme pages', async () => {
    renderNav('/settings/themes');

    expect(await screen.findByRole('link', { name: 'Themes' })).toHaveAttribute('href', '/settings/themes');
    expect(screen.getByRole('link', { name: 'Bot Settings' })).toHaveAttribute('href', '/settings/app');
  });

  it('opens configuration for CP-4.1 maintenance pages', async () => {
    renderNav('/backups');

    expect(await screen.findByRole('link', { name: 'Backups' })).toHaveAttribute('href', '/backups');
    expect(screen.getByRole('link', { name: 'Updates & Logs' })).toHaveAttribute('href', '/settings/updates');
  });

  it('opens configuration for CP-4.1 operations pages', async () => {
    renderNav('/validation-status');

    expect(await screen.findByRole('link', { name: 'Validation Status' })).toHaveAttribute('href', '/validation-status');
    expect(screen.getByRole('link', { name: 'Follower Sync' })).toHaveAttribute('href', '/tools/followers');
    expect(screen.getByRole('link', { name: 'OBS Connections' })).toHaveAttribute('href', '/obs/connections');
    fireEvent.click(screen.getByRole('button', { name: 'Settings' }));
    expect(await screen.findByRole('link', { name: 'Websocket Queues' })).toHaveAttribute('href', '/settings/websockets');
  });

  it('groups configuration into Settings, Tools, and Points & Rewards like the Blazor menu', async () => {
    renderNav('/settings/app');

    expect(await screen.findByRole('link', { name: 'Bot Settings' })).toHaveAttribute('href', '/settings/app');
    expect(screen.queryByRole('link', { name: 'Backups' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Point Settings' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'OBS Connections' })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Tools' }));
    expect(await screen.findByRole('link', { name: 'Backups' })).toHaveAttribute('href', '/backups');
    fireEvent.click(screen.getByRole('button', { name: 'Points & Rewards' }));
    expect(await screen.findByRole('link', { name: 'Point Settings' })).toHaveAttribute('href', '/settings/points');
  });

  it('hides the Settings group when none of its pages are available', async () => {
    renderNav('/tools/media', (key) => key !== 'TTS', { isStreamer: false, isEditorOrStreamer: true, isModeratorOrStreamer: false });

    expect(await screen.findByRole('link', { name: 'Media Library' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Settings' })).not.toBeInTheDocument();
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
