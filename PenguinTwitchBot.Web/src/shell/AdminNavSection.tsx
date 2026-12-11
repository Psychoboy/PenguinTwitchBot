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
  ArrowDownToDot,
  ArrowLeftRight,
  BadgeCheck,
  Ban,
  Bomb,
  Bot,
  Bug,
  ChartColumn,
  Cable,
  Car,
  ChartLine,
  CircleDot,
  CirclePlay,
  Clapperboard,
  Clock,
  Code,
  Coins,
  Columns3,
  Database,
  DatabaseBackup,
  Dice5,
  Dices,
  Disc,
  FerrisWheel,
  FileAudio,
  Fish,
  Flag,
  Gamepad2,
  Gift,
  Globe,
  HandCoins,
  Hash,
  Heart,
  History,
  Image,
  Images,
  Joystick,
  Key,
  Landmark,
  Layers,
  LayoutDashboard,
  List,
  ListMusic,
  ListOrdered,
  type LucideIcon,
  Medal,
  Megaphone,
  MessageSquare,
  Mic,
  Palette,
  Play,
  Puzzle,
  Quote,
  Radio,
  RefreshCcw,
  RefreshCw,
  Rocket,
  Search,
  Settings,
  Settings2,
  Shield,
  ShieldCheck,
  SlidersHorizontal,
  Sparkles,
  Swords,
  Ticket,
  Timer,
  Trophy,
  UserCheck,
  UserPlus,
  Users,
  Video,
  Wifi,
  Wind,
  Wrench,
  Zap,
} from 'lucide-react';
import { useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { fetchQuickSearch, type QuickSearchItemDto } from '../api/appApi';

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
  '/fishing/admin',
  '/fishing/balance-analysis',
  '/fishing/imageprocessing',
  '/music',
  '/playlists',
  '/bannedsongs',
  '/songcooldowns',
  '/viewplaylist/',
  '/backups',
  '/settings/updates',
  '/settings/bot-auth',
  '/settings/integrations',
  '/settings/app',
  '/settings/themes',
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
  '/tools/media',
  '/games',
  '/games/chat-settings',
  '/games/raffles',
  '/games/themes',
  '/games/parachute',
  '/games/plinko',
  '/games/balloon',
  '/games/curling',
  '/games/golf',
  '/games/racing',
  '/games/ufoclaw',
  '/games/starship',
  '/raidhistory',
  '/community/auto-shoutouts',
  '/community/viewers',
  '/community/viewers/edit',
  '/community/subscribers',
  '/community/connected-viewers',
  '/community/known-bots',
  '/community/quotes',
  '/blacklist',
  '/settings/channel-points',
  '/voices',
  '/settings/points',
  '/settings/loyalty-bonuses',
  '/settings/raidrewards',
  '/settings/announcements',
  '/obs/connections',
  '/tools/followers',
  '/settings/websockets',
  '/validation-status',
  '/tools/analytics',
];

const NAV_ICONS: Record<string, LucideIcon> = {
  '/raidhistory': Users,
  '/musicplayer': CirclePlay,
  '/music': ListMusic,
  '/overlay/editor': Layers,
  '/overlay/fireworks-queue': ListOrdered,
  '/overlay/timer': Timer,
  '/overlay/credits': Clapperboard,
  '/games': LayoutDashboard,
  '/games/parachute': ArrowDownToDot,
  '/games/plinko': CircleDot,
  '/games/balloon': Wind,
  '/games/curling': Disc,
  '/games/golf': Flag,
  '/games/racing': Car,
  '/games/starship': Rocket,
  '/games/ufoclaw': Joystick,
  '/wheelspin': FerrisWheel,
  '/games/chat-settings?game=defuse': Bomb,
  '/games/chat-settings?game=heist': Landmark,
  '/games/chat-settings?game=gamble': Dices,
  '/games/chat-settings?game=slots': Columns3,
  '/games/chat-settings?game=roulette': RefreshCw,
  '/games/chat-settings?game=ffa': Trophy,
  '/games/chat-settings?game=duelgame': Swords,
  '/games/chat-settings?game=roll': Dice5,
  '/games/chat-settings?game=steal': HandCoins,
  '/games/chat-settings?game=first': Medal,
  '/games/raffles': Ticket,
  '/games/themes': Palette,
  '/commands/default': Code,
  '/commands/aliases': ArrowLeftRight,
  '/commands/external': Puzzle,
  '/actions/commands': Zap,
  '/actions/keywords': Key,
  '/actions/audiocommands': FileAudio,
  '/commands/cooldowns': Clock,
  '/actions/manage': SlidersHorizontal,
  '/actions/timers': Timer,
  '/actions/counters': Hash,
  '/actions/globalvariables': Database,
  '/actions/queues': List,
  '/actions/history': History,
  '/community/viewers': Users,
  '/community/subscribers': BadgeCheck,
  '/community/connected-viewers': Wifi,
  '/community/auto-shoutouts': Megaphone,
  '/community/known-bots': Bot,
  '/community/quotes': Quote,
  '/blacklist': Ban,
  '/giveaway': Globe,
  '/giveaway/draw': Gift,
  '/giveaway/settings': Settings,
  '/giveaway/history': History,
  '/giveaway/exclusions': Ban,
  '/settings/bot-auth': ShieldCheck,
  '/settings/app': Settings2,
  '/settings/announcements': Megaphone,
  '/settings/themes': Palette,
  '/settings/websockets': Cable,
  '/settings/integrations': Puzzle,
  '/voices': Mic,
  '/tools/media': Images,
  '/tools/followers': UserCheck,
  '/settings/updates': RefreshCcw,
  '/backups': DatabaseBackup,
  '/validation-status': Bug,
  '/tools/analytics': ChartColumn,
  '/settings/channel-points': Sparkles,
  '/settings/loyalty-bonuses': Heart,
  '/settings/points': Coins,
  '/settings/raidrewards': UserPlus,
  '/obs/connections': Video,
  '/fishing/admin': List,
  '/fishing/imageprocessing': Image,
  '/fishing/balance-analysis': ChartLine,
};

function navIcon(href: string) {
  const Icon = NAV_ICONS[href];
  return Icon ? <Icon size={16} /> : undefined;
}

interface NavGameItem {
  label: string;
  href: string;
  featureKey: string;
}

const OVERLAY_GAME_NAV_ITEMS: NavGameItem[] = [
  { label: 'Parachute Drop', href: '/games/parachute', featureKey: 'DropGames' },
  { label: 'Plinko Bounce', href: '/games/plinko', featureKey: 'DropGames' },
  { label: 'Balloon Ascent', href: '/games/balloon', featureKey: 'DropGames' },
  { label: 'Curling / Shuffleboard', href: '/games/curling', featureKey: 'DropGames' },
  { label: 'Golf (Chip & Putt)', href: '/games/golf', featureKey: 'DropGames' },
  { label: 'Racing', href: '/games/racing', featureKey: 'DropGames' },
  { label: 'Starship Expedition', href: '/games/starship', featureKey: 'DropGames' },
  { label: 'UFO Claw', href: '/games/ufoclaw', featureKey: 'DropGames' },
  { label: 'Wheel Spin', href: '/wheelspin', featureKey: 'WheeledGame' },
];

const CHAT_GAME_NAV_ITEMS: NavGameItem[] = [
  { label: 'Defuse', href: '/games/chat-settings?game=defuse', featureKey: 'Defuse' },
  { label: 'Heist', href: '/games/chat-settings?game=heist', featureKey: 'Heist' },
  { label: 'Gamble', href: '/games/chat-settings?game=gamble', featureKey: 'Gamble' },
  { label: 'Slots', href: '/games/chat-settings?game=slots', featureKey: 'Slots' },
  { label: 'Roulette', href: '/games/chat-settings?game=roulette', featureKey: 'Roulette' },
  { label: 'FFA', href: '/games/chat-settings?game=ffa', featureKey: 'FFA' },
  { label: 'Duel', href: '/games/chat-settings?game=duelgame', featureKey: 'DuelGame' },
  { label: 'Dice Roll', href: '/games/chat-settings?game=roll', featureKey: 'Roll' },
  { label: 'Steal', href: '/games/chat-settings?game=steal', featureKey: 'Steal' },
  { label: 'First', href: '/games/chat-settings?game=first', featureKey: 'First' },
];

const CONFIG_SETTINGS_PATHS = [
  '/settings/bot-auth',
  '/settings/app',
  '/settings/announcements',
  '/settings/themes',
  '/settings/websockets',
  '/settings/integrations',
  '/voices',
];
const CONFIG_TOOLS_PATHS = ['/tools/media', '/tools/followers', '/settings/updates', '/backups', '/validation-status', '/tools/analytics'];
const CONFIG_POINTS_PATHS = ['/settings/channel-points', '/settings/loyalty-bonuses', '/settings/points', '/settings/raidrewards'];
const CONFIG_PATHS = [...CONFIG_SETTINGS_PATHS, ...CONFIG_TOOLS_PATHS, ...CONFIG_POINTS_PATHS, '/obs/connections'];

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
                  {searchQuery.isError && !searchQuery.data ? (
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
            defaultOpened={['/raidhistory', '/music', '/playlists', '/bannedsongs', '/songcooldowns', '/viewplaylist', '/overlay/'].some((p) =>
              location.pathname.startsWith(p)
            )}
            className="ptb-nav-link"
          >
            <NavLink leftSection={navIcon('/raidhistory')} component={Link} to="/raidhistory" label="Raid History" active={location.pathname === '/raidhistory'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/musicplayer')}
              component="a"
              href="/musicplayer"
              target="_blank"
              rel="noreferrer"
              label="Music Player"
                            className="ptb-nav-link"
            />
            <NavLink leftSection={navIcon('/music')}
              component={Link}
              to="/music"
              label="Music Manager"
              active={
                ['/music', '/playlists', '/bannedsongs', '/songcooldowns'].includes(location.pathname) ||
                location.pathname.startsWith('/viewplaylist/')
              }
              className="ptb-nav-link"
            />
            <NavLink leftSection={navIcon('/overlay/editor')} component={Link} to="/overlay/editor" label="Overlay Editor" active={location.pathname === '/overlay/editor'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/overlay/fireworks-queue')} component={Link} to="/overlay/fireworks-queue" label="Fireworks Queue" active={location.pathname === '/overlay/fireworks-queue'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/overlay/timer')} component={Link} to="/overlay/timer" label="Stream Timer" active={location.pathname === '/overlay/timer'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/overlay/credits')} component={Link} to="/overlay/credits" label="Stream Credits" active={location.pathname === '/overlay/credits'} className="ptb-nav-link" />
          </NavLink>

          <NavLink
            component="button"
            type="button"
            label="Games"
            leftSection={<Gamepad2 size={16} />}
            defaultOpened={location.pathname.startsWith('/games') || location.pathname === '/wheelspin'}
            className="ptb-nav-link"
          >
            <NavLink leftSection={navIcon('/games')} component={Link} to="/games" label="All Games" active={location.pathname === '/games'} className="ptb-nav-link" />
            <NavLink leftSection={<Layers size={16} />}
              component="button"
              type="button"
              label="Overlay Games"
              defaultOpened={
                location.pathname === '/wheelspin' ||
                OVERLAY_GAME_NAV_ITEMS.some((g) => location.pathname === g.href)
              }
              className="ptb-nav-link"
            >
              {OVERLAY_GAME_NAV_ITEMS.filter((g) => isFeatureEnabled(g.featureKey, true)).map((g) =>
                isSpaHref(g.href) ? (
                  <NavLink leftSection={navIcon(g.href)}
                    key={g.href}
                    component={Link}
                    to={g.href}
                    label={g.label}
                    active={location.pathname === g.href}
                    className="ptb-nav-link"
                  />
                ) : (
                  <NavLink leftSection={navIcon(g.href)}
                    key={g.href}
                    component="a"
                    href={g.href}
                    label={g.label}
                    className="ptb-nav-link"
                  />
                ),
              )}
            </NavLink>
            <NavLink leftSection={<MessageSquare size={16} />}
              component="button"
              type="button"
              label="Chat Games"
              defaultOpened={
                location.pathname === '/games/chat-settings' || location.pathname === '/games/raffles'
              }
              className="ptb-nav-link"
            >
              {CHAT_GAME_NAV_ITEMS.filter((g) => isFeatureEnabled(g.featureKey, true)).map((g) => {
                const currentFull = `${location.pathname}${location.search}`;
                return (
                  <NavLink leftSection={navIcon(g.href)}
                    key={g.href}
                    component={Link}
                    to={g.href}
                    label={g.label}
                    active={currentFull.toLowerCase() === g.href.toLowerCase()}
                    className="ptb-nav-link"
                  />
                );
              })}
              <NavLink leftSection={navIcon('/games/raffles')}
                component={Link}
                to="/games/raffles"
                label="Raffle Defaults"
                active={location.pathname === '/games/raffles'}
                className="ptb-nav-link"
              />
            </NavLink>
            {isFeatureEnabled('DropGames', true) && (
              <NavLink leftSection={navIcon('/games/themes')} component={Link} to="/games/themes" label="Themes & Assets" active={location.pathname === '/games/themes'} className="ptb-nav-link" />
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
            <NavLink leftSection={navIcon('/commands/default')} component={Link} to="/commands/default" label="Default Commands" active={location.pathname === '/commands/default'} className="ptb-nav-link" />
            {isFeatureEnabled('Alias', true) && (
              <NavLink leftSection={navIcon('/commands/aliases')} component={Link} to="/commands/aliases" label="Aliases" active={location.pathname === '/commands/aliases'} className="ptb-nav-link" />
            )}
            <NavLink leftSection={navIcon('/commands/external')} component={Link} to="/commands/external" label="External Commands" active={location.pathname === '/commands/external'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/actions/commands')} component={Link} to="/actions/commands" label="Action Commands" active={location.pathname === '/actions/commands'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/actions/keywords')} component={Link} to="/actions/keywords" label="Keywords" active={location.pathname === '/actions/keywords' || location.pathname === '/keywords'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/actions/audiocommands')} component={Link} to="/actions/audiocommands" label="Audio Commands" active={location.pathname === '/actions/audiocommands'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/commands/cooldowns')} component={Link} to="/commands/cooldowns" label="Command Cooldowns" active={location.pathname === '/commands/cooldowns'} className="ptb-nav-link" />
          </NavLink>

          <NavLink
            component="button"
            type="button"
            label="Actions"
            leftSection={<Play size={16} />}
            defaultOpened={['/actions/manage', '/actions/timers', '/actions/counters', '/actions/globalvariables', '/actions/queues', '/actions/history'].some((p) => location.pathname.startsWith(p))}
            className="ptb-nav-link"
          >
            <NavLink leftSection={navIcon('/actions/manage')} component={Link} to="/actions/manage" label="Manage Actions" active={location.pathname === '/actions/manage'} className="ptb-nav-link" />
            {isFeatureEnabled('AutoTimer', true) && (
              <NavLink leftSection={navIcon('/actions/timers')} component={Link} to="/actions/timers" label="Timers" active={location.pathname === '/actions/timers'} className="ptb-nav-link" />
            )}
            <NavLink leftSection={navIcon('/actions/counters')} component={Link} to="/actions/counters" label="Counters" active={location.pathname === '/actions/counters'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/actions/globalvariables')} component={Link} to="/actions/globalvariables" label="Global Variables" active={location.pathname === '/actions/globalvariables'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/actions/queues')} component={Link} to="/actions/queues" label="Queues" active={location.pathname === '/actions/queues'} className="ptb-nav-link" />
            <NavLink leftSection={navIcon('/actions/history')} component={Link} to="/actions/history" label="History" active={location.pathname === '/actions/history'} className="ptb-nav-link" />
          </NavLink>

          <NavLink
            component="button"
            type="button"
            label="Community"
            leftSection={<Users size={16} />}
            defaultOpened={location.pathname.startsWith('/community/') || location.pathname.startsWith('/blacklist')}
            className="ptb-nav-link"
          >
            {isModeratorOrStreamer && (
              <NavLink leftSection={navIcon('/community/viewers')} component={Link} to="/community/viewers" label="Viewers" active={location.pathname.startsWith('/community/viewers')} className="ptb-nav-link" />
            )}
            <NavLink leftSection={navIcon('/community/subscribers')} component={Link} to="/community/subscribers" label="Subscribers" active={location.pathname === '/community/subscribers'} className="ptb-nav-link" />
            {isModeratorOrStreamer && (
              <NavLink leftSection={navIcon('/community/connected-viewers')} component={Link} to="/community/connected-viewers" label="Connected Viewers" active={location.pathname === '/community/connected-viewers'} className="ptb-nav-link" />
            )}
            <NavLink leftSection={navIcon('/community/auto-shoutouts')} component={Link} to="/community/auto-shoutouts" label="Auto Shoutouts" active={location.pathname === '/community/auto-shoutouts'} className="ptb-nav-link" />
            {isModeratorOrStreamer && (
              <NavLink leftSection={navIcon('/community/known-bots')} component={Link} to="/community/known-bots" label="Known Bots" active={location.pathname === '/community/known-bots'} className="ptb-nav-link" />
            )}
            {isFeatureEnabled('QuoteSystem', true) && (
              <NavLink leftSection={navIcon('/community/quotes')} component={Link} to="/community/quotes" label="Manage Quotes" active={location.pathname === '/community/quotes'} className="ptb-nav-link" />
            )}
            <NavLink leftSection={navIcon('/blacklist')} component={Link} to="/blacklist" label="Blacklist" active={location.pathname.startsWith('/blacklist')} className="ptb-nav-link" />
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
              <NavLink leftSection={navIcon('/giveaway')} component={Link} to="/giveaway" label="Viewer Giveaway Page" active={location.pathname === '/giveaway'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/giveaway/draw')} component={Link} to="/giveaway/draw" label="Draw Giveaway" active={location.pathname === '/giveaway/draw'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/giveaway/settings')} component={Link} to="/giveaway/settings" label="Giveaway Settings" active={location.pathname === '/giveaway/settings'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/giveaway/history')} component={Link} to="/giveaway/history" label="Giveaway History" active={location.pathname === '/giveaway/history'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/giveaway/exclusions')} component={Link} to="/giveaway/exclusions" label="Giveaway Exclusions" active={location.pathname === '/giveaway/exclusions'} className="ptb-nav-link" />
            </NavLink>
          )}

          <NavLink
            component="button"
            type="button"
            label="Configuration"
            leftSection={<Settings size={16} />}
            defaultOpened={CONFIG_PATHS.includes(location.pathname)}
            className="ptb-nav-link"
          >
            {(isStreamer || isFeatureEnabled('TTS', true)) && (
              <NavLink
                component="button"
                type="button"
                label="Settings"
                leftSection={<SlidersHorizontal size={16} />}
                defaultOpened={CONFIG_SETTINGS_PATHS.includes(location.pathname)}
                className="ptb-nav-link"
              >
                {isStreamer && (
                  <NavLink leftSection={navIcon('/settings/bot-auth')} component={Link} to="/settings/bot-auth" label="Bot Authentication" active={location.pathname === '/settings/bot-auth'} className="ptb-nav-link" />
                )}
                {isStreamer && (
                  <NavLink leftSection={navIcon('/settings/app')} component={Link} to="/settings/app" label="Bot Settings" active={location.pathname === '/settings/app'} className="ptb-nav-link" />
                )}
                {isStreamer && (
                  <NavLink leftSection={navIcon('/settings/announcements')} component={Link} to="/settings/announcements" label="Announcements" active={location.pathname === '/settings/announcements'} className="ptb-nav-link" />
                )}
                {isStreamer && (
                  <NavLink leftSection={navIcon('/settings/themes')} component={Link} to="/settings/themes" label="Themes" active={location.pathname === '/settings/themes'} className="ptb-nav-link" />
                )}
                {isStreamer && (
                  <NavLink leftSection={navIcon('/settings/websockets')} component={Link} to="/settings/websockets" label="Websocket Queues" active={location.pathname === '/settings/websockets'} className="ptb-nav-link" />
                )}
                {isStreamer && (
                  <NavLink leftSection={navIcon('/settings/integrations')} component={Link} to="/settings/integrations" label="Integrations" active={location.pathname === '/settings/integrations'} className="ptb-nav-link" />
                )}
                {isFeatureEnabled('TTS', true) && (
                  <NavLink leftSection={navIcon('/voices')} component={Link} to="/voices" label="Voices" active={location.pathname === '/voices'} className="ptb-nav-link" />
                )}
              </NavLink>
            )}
            <NavLink
              component="button"
              type="button"
              label="Tools"
              leftSection={<Wrench size={16} />}
              defaultOpened={CONFIG_TOOLS_PATHS.includes(location.pathname)}
              className="ptb-nav-link"
            >
              <NavLink leftSection={navIcon('/tools/media')} component={Link} to="/tools/media" label="Media Library" active={location.pathname === '/tools/media'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/tools/followers')} component={Link} to="/tools/followers" label="Follower Sync" active={location.pathname === '/tools/followers'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/settings/updates')} component={Link} to="/settings/updates" label="Updates & Logs" active={location.pathname === '/settings/updates'} className="ptb-nav-link" />
              {isStreamer && (
                <NavLink leftSection={navIcon('/backups')} component={Link} to="/backups" label="Backups" active={location.pathname === '/backups'} className="ptb-nav-link" />
              )}
              <NavLink leftSection={navIcon('/validation-status')} component={Link} to="/validation-status" label="Validation Status" active={location.pathname === '/validation-status'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/tools/analytics')} component={Link} to="/tools/analytics" label="Usage Analytics" active={location.pathname === '/tools/analytics'} className="ptb-nav-link" />
            </NavLink>
            <NavLink
              component="button"
              type="button"
              label="Points & Rewards"
              leftSection={<Trophy size={16} />}
              defaultOpened={CONFIG_POINTS_PATHS.includes(location.pathname)}
              className="ptb-nav-link"
            >
              <NavLink leftSection={navIcon('/settings/channel-points')} component={Link} to="/settings/channel-points" label="Channel Points" active={location.pathname === '/settings/channel-points'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/settings/loyalty-bonuses')} component={Link} to="/settings/loyalty-bonuses" label="Loyalty Bonuses" active={location.pathname === '/settings/loyalty-bonuses'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/settings/points')} component={Link} to="/settings/points" label="Point Settings" active={location.pathname === '/settings/points'} className="ptb-nav-link" />
              <NavLink leftSection={navIcon('/settings/raidrewards')} component={Link} to="/settings/raidrewards" label="Raid Rewards" active={location.pathname === '/settings/raidrewards'} className="ptb-nav-link" />
            </NavLink>
            <NavLink leftSection={navIcon('/obs/connections')} component={Link} to="/obs/connections" label="OBS Connections" active={location.pathname === '/obs/connections'} className="ptb-nav-link" />
          </NavLink>

          {isFeatureEnabled('Fishing', false) && (
            <NavLink
              component="button"
              type="button"
              label="Fishing Admin"
              leftSection={<Fish size={16} />}
              defaultOpened={
                location.pathname === '/fishing/admin' ||
                location.pathname === '/fishing/imageprocessing' ||
                location.pathname === '/fishing/balance-analysis'
              }
              className="ptb-nav-link"
            >
              <NavLink leftSection={navIcon('/fishing/admin')}
                component={Link}
                to="/fishing/admin"
                label="Manage Fish & Shop"
                active={location.pathname === '/fishing/admin'}
                className="ptb-nav-link"
              />
              <NavLink leftSection={navIcon('/fishing/imageprocessing')}
                component={Link}
                to="/fishing/imageprocessing"
                label="Manage Images"
                active={location.pathname === '/fishing/imageprocessing'}
                className="ptb-nav-link"
              />
              <NavLink leftSection={navIcon('/fishing/balance-analysis')}
                component={Link}
                to="/fishing/balance-analysis"
                label="Balance Analysis"
                active={location.pathname === '/fishing/balance-analysis'}
                className="ptb-nav-link"
              />
            </NavLink>
          )}
        </>
      )}

      {isModeratorOrStreamer && (
        <NavLink component="button" type="button" label="Moderator" leftSection={<Shield size={16} />} className="ptb-nav-link">
          <NavLink leftSection={navIcon('/community/viewers')} component={Link} to="/community/viewers" label="Viewers" active={location.pathname.startsWith('/community/viewers')} className="ptb-nav-link" />
          <NavLink leftSection={navIcon('/community/known-bots')} component={Link} to="/community/known-bots" label="Known Bots" active={location.pathname === '/community/known-bots'} className="ptb-nav-link" />
          <NavLink leftSection={navIcon('/community/connected-viewers')} component={Link} to="/community/connected-viewers" label="Connected Viewers" active={location.pathname === '/community/connected-viewers'} className="ptb-nav-link" />
          {isFeatureEnabled('QuoteSystem', true) && (
            <NavLink leftSection={navIcon('/community/quotes')} component={Link} to="/community/quotes" label="Manage Quotes" active={location.pathname === '/community/quotes'} className="ptb-nav-link" />
          )}
        </NavLink>
      )}
    </>
  );
}
