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
            defaultOpened={['/music', '/playlists', '/bannedsongs', '/songcooldowns', '/viewplaylist'].some((p) =>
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
            <NavLink component="a" href="/overlay/editor" label="Overlay Editor" className="ptb-nav-link" />
            <NavLink component="a" href="/overlay/fireworks-queue" label="Fireworks Queue" className="ptb-nav-link" />
            <NavLink component="a" href="/overlay/timer" label="Stream Timer" className="ptb-nav-link" />
            <NavLink component="a" href="/overlay/credits" label="Stream Credits" className="ptb-nav-link" />
          </NavLink>

          <NavLink component="button" type="button" label="Games" leftSection={<Gamepad2 size={16} />} className="ptb-nav-link">
            <NavLink component="a" href="/games" label="All Games" className="ptb-nav-link" />
            <NavLink component="a" href="/games/raffles" label="Raffle Defaults" className="ptb-nav-link" />
            {isFeatureEnabled('DropGames', true) && (
              <NavLink component="a" href="/games/themes" label="Themes & Assets" className="ptb-nav-link" />
            )}
          </NavLink>

          <NavLink component="button" type="button" label="Commands" leftSection={<Code size={16} />} className="ptb-nav-link">
            <NavLink component="a" href="/commands/default" label="Default Commands" className="ptb-nav-link" />
            {isFeatureEnabled('Alias', true) && (
              <NavLink component="a" href="/commands/aliases" label="Aliases" className="ptb-nav-link" />
            )}
            <NavLink component="a" href="/commands/external" label="External Commands" className="ptb-nav-link" />
            <NavLink component="a" href="/actions/commands" label="Action Commands" className="ptb-nav-link" />
            <NavLink component="a" href="/actions/keywords" label="Keywords" className="ptb-nav-link" />
            <NavLink component="a" href="/actions/audiocommands" label="Audio Commands" className="ptb-nav-link" />
            <NavLink component="a" href="/commands/cooldowns" label="Command Cooldowns" className="ptb-nav-link" />
          </NavLink>

          <NavLink component="button" type="button" label="Actions" leftSection={<Play size={16} />} className="ptb-nav-link">
            <NavLink component="a" href="/actions/manage" label="Manage Actions" className="ptb-nav-link" />
            {isFeatureEnabled('AutoTimer', true) && (
              <NavLink component="a" href="/actions/timers" label="Timers" className="ptb-nav-link" />
            )}
            <NavLink component="a" href="/actions/counters" label="Counters" className="ptb-nav-link" />
            <NavLink component="a" href="/actions/globalvariables" label="Global Variables" className="ptb-nav-link" />
            <NavLink component="a" href="/actions/queues" label="Queues" className="ptb-nav-link" />
            <NavLink component="a" href="/actions/history" label="History" className="ptb-nav-link" />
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
            <NavLink component="button" type="button" label="Giveaways" leftSection={<Gift size={16} />} className="ptb-nav-link">
              <NavLink component={Link} to="/giveaway" label="Viewer Giveaway Page" className="ptb-nav-link" />
              <NavLink component="a" href="/giveaway/draw" label="Draw Giveaway" className="ptb-nav-link" />
              <NavLink component="a" href="/giveaway/settings" label="Giveaway Settings" className="ptb-nav-link" />
              <NavLink component="a" href="/giveaway/history" label="Giveaway History" className="ptb-nav-link" />
              <NavLink component="a" href="/giveaway/exclusions" label="Giveaway Exclusions" className="ptb-nav-link" />
            </NavLink>
          )}

          <NavLink component="button" type="button" label="Configuration" leftSection={<Settings size={16} />} className="ptb-nav-link">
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
            <NavLink component="a" href="/tools/media" label="Media Library" className="ptb-nav-link" />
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
