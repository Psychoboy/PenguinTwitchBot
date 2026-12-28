import { AppShell, MantineProvider } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AppNavigation } from './AppNavigation';
import { ADMIN_SECTIONS, isNavGroup, searchNavPages, visibleItems, type NavContext, type NavItem, type NavPage } from './navCatalog';

const VIEWER: NavContext = {
  isAuthenticated: true,
  isStreamer: false,
  isEditorOrStreamer: false,
  isModeratorOrStreamer: false,
  isFeatureEnabled: () => true,
};
const STREAMER: NavContext = { ...VIEWER, isStreamer: true, isEditorOrStreamer: true, isModeratorOrStreamer: true };
const EDITOR: NavContext = { ...VIEWER, isEditorOrStreamer: true };
const MODERATOR: NavContext = { ...VIEWER, isModeratorOrStreamer: true };

function renderNav(path: string, ctx: NavContext = STREAMER) {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MantineProvider>
        <MemoryRouter initialEntries={[path]}>
          <AppShell navbar={{ width: 260, breakpoint: 'md' }}>
            <AppShell.Navbar>
              <AppNavigation ctx={ctx} />
            </AppShell.Navbar>
          </AppShell>
        </MemoryRouter>
      </MantineProvider>
    </QueryClientProvider>
  );
}

const flatten = (items: NavItem[]): NavPage[] => items.flatMap((item) => (isNavGroup(item) ? flatten(item.items) : [item]));
const adminPages = (ctx: NavContext) => flatten(ADMIN_SECTIONS.flatMap((s) => visibleItems(s.groups, ctx)));
const groupNames = () => screen.getAllByRole('button').map((b) => b.textContent);
const mockSearch = (results: unknown[] = []) =>
  vi.spyOn(globalThis, 'fetch').mockImplementation(() => Promise.resolve(new Response(JSON.stringify({ results }), { status: 200 })));

describe('AppNavigation', () => {
  afterEach(() => vi.restoreAllMocks());

  it('shows streamers the admin groups first and viewer pages last', () => {
    renderNav('/');

    expect(screen.getByRole('link', { name: 'Getting Started' })).toHaveAttribute('href', '/getting-started');
    expect(groupNames()).toEqual([
      'Overlays & OBS',
      'Music',
      'Games',
      'Fishing Admin',
      'Giveaways',
      'Commands',
      'Actions',
      'Viewers',
      'Points & Rewards',
      'Settings',
      'Maintenance',
      'Viewer Pages',
    ]);
    expect(screen.queryByRole('link', { name: 'Leaderboards' })).not.toBeInTheDocument();
  });

  it('keeps the plain viewer menu for viewers', () => {
    renderNav('/', VIEWER);

    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual([
      'Home',
      'Live Games',
      'Commands',
      'Audio Commands',
      'Giveaway',
      'Quotes',
      'Song Requests',
      'Leaderboards',
    ]);
    expect(groupNames()).toEqual(['Fishing']);
    expect(screen.queryByLabelText('Quick Jump search')).not.toBeInTheDocument();
  });

  it('hides the fishing shop and inventory from signed-out visitors', async () => {
    renderNav('/fishing/leaderboard', { ...VIEWER, isAuthenticated: false });

    expect(await screen.findByRole('link', { name: 'Leaderboard' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Shop' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'My Inventory' })).not.toBeInTheDocument();
  });

  it('gives moderators their tools below the viewer pages', async () => {
    renderNav('/', MODERATOR);

    expect(groupNames()).toEqual(['Fishing', 'Moderator']);
    fireEvent.click(screen.getByRole('button', { name: 'Moderator' }));
    expect(await screen.findByRole('link', { name: 'Viewers' })).toHaveAttribute('href', '/community/viewers');
    expect(screen.getByRole('link', { name: 'Known Bots' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Connected Viewers' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Manage Quotes' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Subscribers' })).not.toBeInTheDocument();
  });

  it('hides streamer and moderator pages from editors', () => {
    const labels = adminPages(EDITOR).map((p) => p.label);

    expect(labels).toEqual(expect.arrayContaining(['Subscribers', 'Manage Quotes', 'Voices', 'Updates & Logs', 'OBS Connections']));
    for (const hidden of [
      'Viewers',
      'Connected Viewers',
      'Known Bots',
      'Bot Authentication',
      'Bot Settings',
      'Integrations',
      'Themes',
      'Announcements',
      'Backups',
      'Websocket Queues',
    ]) {
      expect(labels).not.toContain(hidden);
    }
  });

  it('hides groups with nothing in them', () => {
    renderNav('/', { ...EDITOR, isFeatureEnabled: (key) => !['TTS', 'Fishing', 'GiveawayFeature'].includes(key) });

    expect(groupNames()).not.toContain('Settings');
    expect(groupNames()).not.toContain('Fishing Admin');
    expect(groupNames()).not.toContain('Giveaways');
    expect(groupNames()).toContain('Maintenance');
  });

  it('lists every admin page once', () => {
    const hrefs = adminPages(STREAMER).map((p) => p.href);

    expect(hrefs.length).toBeGreaterThan(50);
    expect(new Set(hrefs).size).toBe(hrefs.length);
  });

  it.each([
    ['/viewplaylist/abc', 'Music Manager'],
    ['/community/viewers/edit?name=someone', 'Viewers'],
    ['/keywords', 'Keywords'],
    ['/games/chat-settings?game=heist', 'Heist'],
    ['/backups', 'Backups'],
  ])('opens the group for %s and marks %s', async (path, label) => {
    renderNav(path);

    expect(await screen.findByRole('link', { name: label })).toHaveAttribute('data-active', 'true');
  });

  it('opens the group of a page reached through Quick Jump and keeps others open', async () => {
    mockSearch();
    renderNav('/backups');
    expect(screen.queryByRole('link', { name: 'Raid Rewards' })).not.toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Quick Jump search'), { target: { value: 'raid rewards' } });
    fireEvent.click(await screen.findByRole('link', { name: /Raid Rewards/ }));

    await waitFor(() => expect(screen.getByRole('link', { name: 'Raid Rewards' })).toHaveAttribute('data-active', 'true'));
    expect(screen.getByRole('link', { name: 'Backups' })).toBeInTheDocument();
  });

  it('can find every admin page through Quick Jump by its name', () => {
    const missing = adminPages(STREAMER).filter((p) => !searchNavPages(p.label, STREAMER).some((r) => r.href === p.href));

    expect(missing).toEqual([]);
  });

  it('shows results with their menu path, filtered by role and feature', () => {
    const ctx: NavContext = { ...EDITOR, isFeatureEnabled: (key) => key !== 'TTS' };

    expect(searchNavPages('analytics usage', ctx).map((r) => [r.title, r.path])).toEqual([['Usage Analytics', 'Maintenance']]);
    expect(searchNavPages('heist', ctx).map((r) => [r.href, r.path])).toEqual([['/games/chat-settings?game=heist', 'Games > Chat Games']]);
    expect(searchNavPages('banned songs', ctx).map((r) => r.path)).toEqual(['Music > Music Manager']);
    expect(searchNavPages('backups', ctx)).toEqual([]);
    expect(searchNavPages('voices', ctx)).toEqual([]);
    expect(searchNavPages('backups', STREAMER).map((r) => r.href)).toEqual(['/backups']);
  });

  it('lists matching pages right away and adds records from the server', async () => {
    mockSearch([{ title: 'Analytics Bonus', href: '/actions/manage?actionId=a1', category: 'Actions', resultType: 'Action', subtitle: 'Action' }]);
    renderNav('/');

    fireEvent.change(screen.getByLabelText('Quick Jump search'), { target: { value: 'analytics' } });

    expect(screen.getByRole('link', { name: /Usage Analytics/ })).toHaveAttribute('href', '/tools/analytics');
    expect(await screen.findByRole('link', { name: /Analytics Bonus/ })).toHaveAttribute('href', '/actions/manage?actionId=a1');
  });
});
