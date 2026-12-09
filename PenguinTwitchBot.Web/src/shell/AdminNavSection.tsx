import {
  Button,
  Divider,
  Group,
  Loader,
  NavLink,
  Paper,
  Stack,
  Text,
  TextInput,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import {
  Code,
  Fish,
  Gamepad2,
  Gift,
  Music,
  Play,
  Radio,
  Search,
  Settings,
  Shield,
  Users,
} from 'lucide-react';
import { useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { fetchQuickSearch } from '../api/client';
import type { QuickSearchItemDto } from '../api/types';

const SPA_ROUTE_PREFIXES = [
  '/commands',
  '/acommands',
  '/quotes',
  '/leaderboards',
  '/songrequests',
  '/giveaway',
  '/play',
  '/fishing/leaderboard',
  '/fishing/tournaments',
  '/fishing/help',
  '/fishing/shop',
  '/fishing/inventory',
  '/music',
  '/playlists',
  '/bannedsongs',
  '/songcooldowns',
  '/viewplaylist/',
  '/musicplayer',
  '/overlay/editor',
  '/overlay/fireworks-queue',
  '/overlay/timer',
  '/overlay/credits',
  '/giveaway/draw',
  '/giveaway/settings',
  '/giveaway/history',
  '/giveaway/exclusions',
  '/wheelspin',
  '/commands/default',
  '/commands/aliases',
  '/commands/external',
  '/actions/commands',
  '/actions/keywords',
  '/keywords',
  '/actions/audiocommands',
  '/commands/cooldowns',
  '/actions/timers',
  '/actions/counters',
  '/actions/globalvariables',
  '/actions/queues',
  '/actions/history',
  '/actions/manage',
];

function isSpaHref(href: string): boolean {
  const clean = href.split(/[?#]/)[0].toLowerCase();
  return SPA_ROUTE_PREFIXES.some((prefix) =>
    prefix.endsWith('/') ? clean.startsWith(prefix) : clean === prefix
  );
}

interface AdminNavSectionProps {
  isStreamer: boolean;
  isEditorOrStreamer: boolean;
  isModeratorOrStreamer: boolean;
  isFeatureEnabled: (key: string, defaultValue?: boolean) => boolean;
}

export function AdminNavSection({
  isStreamer,
  isEditorOrStreamer,
  isModeratorOrStreamer,
  isFeatureEnabled,
}: AdminNavSectionProps) {
  const location = useLocation();
  const [searchText, setSearchText] = useState('');
  const [debouncedQuery] = useDebouncedValue(searchText, 250);

  const searchQuery = useQuery({
    queryKey: ['quick-search', debouncedQuery.trim()],
    queryFn: ({ signal }) => fetchQuickSearch(debouncedQuery.trim(), signal),
    enabled: isEditorOrStreamer && debouncedQuery.trim().length > 0,
    staleTime: 30 * 1000,
  });

  if (!isEditorOrStreamer && !isModeratorOrStreamer) {
    return null;
  }

  return (
    <>
      <Divider my="sm" color="var(--ptb-divider)" />

      {isEditorOrStreamer && (
        <>
          <Paper withBorder className="ptb-surface" p="xs" mb="xs" radius="sm">
            <Stack gap={6}>
              <Text size="xs" tt="uppercase" fw={700} c="dimmed">
                Quick Jump
              </Text>
              <TextInput
                size="xs"
                placeholder="Search commands, actions..."
                leftSection={searchQuery.isFetching ? <Loader size={12} /> : <Search size={13} />}
                value={searchText}
                onChange={(e) => setSearchText(e.currentTarget.value)}
                aria-label="Quick Jump search"
              />
              {debouncedQuery.trim().length > 0 && !searchQuery.isFetching && (
                <Stack gap={4} mah={340} style={{ overflowY: 'auto' }}>
                  {searchQuery.isError ? (
                    <Group justify="space-between" align="center" px={4} gap="xs">
                      <Text size="xs" c="ptbError">
                        Search failed.
                      </Text>
                      <Button size="compact-xs" variant="subtle" onClick={() => void searchQuery.refetch()}>
                        Retry
                      </Button>
                    </Group>
                  ) : (searchQuery.data?.results ?? []).length === 0 ? (
                    <Text size="xs" c="dimmed" px={4}>
                      No matching items found.
                    </Text>
                  ) : (
                    Array.from(
                      searchQuery.data!.results.reduce((map, item) => {
                        const list = map.get(item.category) ?? [];
                        list.push(item);
                        map.set(item.category, list);
                        return map;
                      }, new Map<string, QuickSearchItemDto[]>())
                    ).map(([category, items]) => (
                      <Stack key={category} gap={2}>
                        <Text
                          size="xs"
                          fw={700}
                          tt="uppercase"
                          px={6}
                          pt={4}
                          style={{ color: 'var(--ptb-primary)', fontSize: '0.68rem', letterSpacing: '0.5px' }}
                        >
                          {category}
                        </Text>
                        {items.map((item, idx) =>
                          isSpaHref(item.href) ? (
                            <NavLink
                              key={`${item.href}-${idx}`}
                              component={Link}
                              to={item.href}
                              label={item.title}
                              description={item.subtitle || undefined}
                              onClick={() => setSearchText('')}
                              className="ptb-nav-link"
                              py={4}
                            />
                          ) : (
                            <NavLink
                              key={`${item.href}-${idx}`}
                              component="a"
                              href={item.href}
                              label={item.title}
                              description={item.subtitle || undefined}
                              onClick={() => setSearchText('')}
                              className="ptb-nav-link"
                              py={4}
                            />
                          )
                        )}
                      </Stack>
                    ))
                  )}
                </Stack>
              )}
            </Stack>
          </Paper>

          <NavLink
            component="button"
            type="button"
            label="Stream Tools"
            leftSection={<Radio size={16} />}
            defaultOpened={['/music', '/playlists', '/bannedsongs', '/songcooldowns', '/viewplaylist', '/overlay/'].some((p) =>
              location.pathname.startsWith(p)
            )}
            className="ptb-nav-link"
          >
            <NavLink component="a" href="/raidhistory" label="Raid History" className="ptb-nav-link" />
            <NavLink
              component="a"
              href="/musicplayer"
              target="_blank"
              rel="noreferrer"
              label="Music Player"
              leftSection={<Music size={14} />}
              className="ptb-nav-link"
            />
            <NavLink
              component={Link}
              to="/music"
              label="Music Manager"
              active={['/music', '/playlists', '/bannedsongs', '/songcooldowns'].includes(location.pathname)}
              className="ptb-nav-link"
            />
            <NavLink component={Link} to="/overlay/editor" label="Overlay Editor" active={location.pathname === '/overlay/editor'} className="ptb-nav-link" />
            <NavLink component={Link} to="/overlay/fireworks-queue" label="Fireworks Queue" active={location.pathname === '/overlay/fireworks-queue'} className="ptb-nav-link" />
            <NavLink component={Link} to="/overlay/timer" label="Stream Timer" active={location.pathname === '/overlay/timer'} className="ptb-nav-link" />
            <NavLink component={Link} to="/overlay/credits" label="Stream Credits" active={location.pathname === '/overlay/credits'} className="ptb-nav-link" />
          </NavLink>

          <NavLink
            component="button"
            type="button"
            label="Games"
            leftSection={<Gamepad2 size={16} />}
            defaultOpened={location.pathname === '/wheelspin'}
            className="ptb-nav-link"
          >
            <NavLink component="a" href="/games" label="All Games" className="ptb-nav-link" />
            {isFeatureEnabled('WheeledGame', true) && (
              <NavLink component={Link} to="/wheelspin" label="Wheel Spins" active={location.pathname === '/wheelspin'} className="ptb-nav-link" />
            )}
            <NavLink component="a" href="/games/raffles" label="Raffle Defaults" className="ptb-nav-link" />
            {isFeatureEnabled('DropGames', true) && (
              <NavLink component="a" href="/games/themes" label="Themes & Assets" className="ptb-nav-link" />
            )}
          </NavLink>

          <NavLink
            component="button"
            type="button"
            label="Commands"
            leftSection={<Code size={16} />}
            defaultOpened={['/commands/', '/actions/commands', '/actions/keywords', '/actions/audiocommands', '/keywords'].some((p) => location.pathname.startsWith(p))}
            className="ptb-nav-link"
          >
            <NavLink component={Link} to="/commands/default" label="Default Commands" active={location.pathname === '/commands/default'} className="ptb-nav-link" />
            {isFeatureEnabled('Alias', true) && (
              <NavLink component={Link} to="/commands/aliases" label="Aliases" active={location.pathname === '/commands/aliases'} className="ptb-nav-link" />
            )}
            <NavLink component={Link} to="/commands/external" label="External Commands" active={location.pathname === '/commands/external'} className="ptb-nav-link" />
            <NavLink component={Link} to="/actions/commands" label="Action Commands" active={location.pathname === '/actions/commands'} className="ptb-nav-link" />
            <NavLink component={Link} to="/actions/keywords" label="Keywords" active={location.pathname === '/actions/keywords' || location.pathname === '/keywords'} className="ptb-nav-link" />
            <NavLink component={Link} to="/actions/audiocommands" label="Audio Commands" active={location.pathname === '/actions/audiocommands'} className="ptb-nav-link" />
            <NavLink component={Link} to="/commands/cooldowns" label="Command Cooldowns" active={location.pathname === '/commands/cooldowns'} className="ptb-nav-link" />
          </NavLink>

          <NavLink
            component="button"
            type="button"
            label="Actions"
            leftSection={<Play size={16} />}
            defaultOpened={['/actions/manage', '/actions/timers', '/actions/counters', '/actions/globalvariables', '/actions/queues', '/actions/history'].some((p) => location.pathname.startsWith(p))}
            className="ptb-nav-link"
          >
            <NavLink component={Link} to="/actions/manage" label="Manage Actions" active={location.pathname === '/actions/manage'} className="ptb-nav-link" />
            {isFeatureEnabled('AutoTimer', true) && (
              <NavLink component={Link} to="/actions/timers" label="Timers" active={location.pathname === '/actions/timers'} className="ptb-nav-link" />
            )}
            <NavLink component={Link} to="/actions/counters" label="Counters" active={location.pathname === '/actions/counters'} className="ptb-nav-link" />
            <NavLink component={Link} to="/actions/globalvariables" label="Global Variables" active={location.pathname === '/actions/globalvariables'} className="ptb-nav-link" />
            <NavLink component={Link} to="/actions/queues" label="Queues" active={location.pathname === '/actions/queues'} className="ptb-nav-link" />
            <NavLink component={Link} to="/actions/history" label="History" active={location.pathname === '/actions/history'} className="ptb-nav-link" />
          </NavLink>

          <NavLink component="button" type="button" label="Community" leftSection={<Users size={16} />} className="ptb-nav-link">
            <NavLink component="a" href="/community/viewers" label="Viewers" className="ptb-nav-link" />
            <NavLink component="a" href="/community/subscribers" label="Subscribers" className="ptb-nav-link" />
            <NavLink component="a" href="/community/connected-viewers" label="Connected Viewers" className="ptb-nav-link" />
            <NavLink component="a" href="/community/auto-shoutouts" label="Auto Shoutouts" className="ptb-nav-link" />
            <NavLink component="a" href="/community/known-bots" label="Known Bots" className="ptb-nav-link" />
            {isFeatureEnabled('QuoteSystem', true) && (
              <NavLink component="a" href="/community/quotes" label="Manage Quotes" className="ptb-nav-link" />
            )}
            <NavLink component="a" href="/blacklist" label="Blacklist" className="ptb-nav-link" />
          </NavLink>

          {isFeatureEnabled('GiveawayFeature', true) && (
            <NavLink
              component="button"
              type="button"
              label="Giveaways"
              leftSection={<Gift size={16} />}
              defaultOpened={location.pathname.startsWith('/giveaway')}
              className="ptb-nav-link"
            >
              <NavLink component={Link} to="/giveaway" label="Viewer Giveaway Page" active={location.pathname === '/giveaway'} className="ptb-nav-link" />
              <NavLink component={Link} to="/giveaway/draw" label="Draw Giveaway" active={location.pathname === '/giveaway/draw'} className="ptb-nav-link" />
              <NavLink component={Link} to="/giveaway/settings" label="Giveaway Settings" active={location.pathname === '/giveaway/settings'} className="ptb-nav-link" />
              <NavLink component={Link} to="/giveaway/history" label="Giveaway History" active={location.pathname === '/giveaway/history'} className="ptb-nav-link" />
              <NavLink component={Link} to="/giveaway/exclusions" label="Giveaway Exclusions" active={location.pathname === '/giveaway/exclusions'} className="ptb-nav-link" />
            </NavLink>
          )}

          <NavLink
            component="button"
            type="button"
            label="Configuration"
            leftSection={<Settings size={16} />}
            defaultOpened={location.pathname === '/tools/media'}
            className="ptb-nav-link"
          >
            <NavLink component="a" href="/settings/bot-auth" label="Bot Authentication" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/app" label="Bot Settings" className="ptb-nav-link" />
            {isStreamer && (
              <NavLink component="a" href="/settings/announcements" label="Announcements" className="ptb-nav-link" />
            )}
            <NavLink component="a" href="/settings/themes" label="Themes" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/websockets" label="Websocket Queues" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/integrations" label="Integrations" className="ptb-nav-link" />
            {isFeatureEnabled('TTS', true) && (
              <NavLink component="a" href="/voices" label="Voices" className="ptb-nav-link" />
            )}
            <NavLink component={Link} to="/tools/media" label="Media Library" active={location.pathname === '/tools/media'} className="ptb-nav-link" />
            <NavLink component="a" href="/tools/followers" label="Follower Sync" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/updates" label="Updates & Logs" className="ptb-nav-link" />
            <NavLink component="a" href="/backups" label="Backups" className="ptb-nav-link" />
            <NavLink component="a" href="/validation-status" label="Validation Status" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/channel-points" label="Channel Points" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/loyalty-bonuses" label="Loyalty Bonuses" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/points" label="Point Settings" className="ptb-nav-link" />
            <NavLink component="a" href="/settings/raidrewards" label="Raid Rewards" className="ptb-nav-link" />
            <NavLink component="a" href="/obs/connections" label="OBS Connections" className="ptb-nav-link" />
          </NavLink>

          {isFeatureEnabled('Fishing', false) && (
            <NavLink component="button" type="button" label="Fishing Admin" leftSection={<Fish size={16} />} className="ptb-nav-link">
              <NavLink component="a" href="/fishing/admin" label="Manage Fish & Shop" className="ptb-nav-link" />
              <NavLink component="a" href="/fishing/imageprocessing" label="Manage Images" className="ptb-nav-link" />
              <NavLink component="a" href="/fishing/balance-analysis" label="Balance Analysis" className="ptb-nav-link" />
            </NavLink>
          )}
        </>
      )}

      {isModeratorOrStreamer && (
        <NavLink component="button" type="button" label="Moderator" leftSection={<Shield size={16} />} className="ptb-nav-link">
          <NavLink component="a" href="/community/viewers" label="Viewers" className="ptb-nav-link" />
          <NavLink component="a" href="/community/known-bots" label="Known Bots" className="ptb-nav-link" />
          <NavLink component="a" href="/community/connected-viewers" label="Connected Viewers" className="ptb-nav-link" />
        </NavLink>
      )}
    </>
  );
}
