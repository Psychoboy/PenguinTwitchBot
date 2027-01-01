import {
  AlignEndHorizontal,
  ArrowDownToDot,
  ArrowLeftRight,
  BadgeCheck,
  Ban,
  Bomb,
  Bot,
  Bug,
  Cable,
  Car,
  ChartColumn,
  ChartLine,
  CircleDot,
  CircleHelp,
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
  Home,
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
  Music,
  Package,
  Palette,
  Play,
  Puzzle,
  Quote,
  RefreshCcw,
  RefreshCw,
  Rocket,
  Settings,
  Settings2,
  Shield,
  ShieldCheck,
  ShoppingCart,
  SlidersHorizontal,
  SmilePlus,
  Sparkles,
  Swords,
  Terminal,
  Ticket,
  Timer,
  Trophy,
  UserCheck,
  UserPlus,
  Users,
  Video,
  Volume2,
  Wifi,
  Wind,
  Wrench,
  Zap,
} from 'lucide-react';

export interface NavContext {
  isAuthenticated: boolean;
  isStreamer: boolean;
  isEditorOrStreamer: boolean;
  isModeratorOrStreamer: boolean;
  isFeatureEnabled: (key: string, defaultValue?: boolean) => boolean;
}

interface NavEntry {
  label: string;
  icon: LucideIcon;
  feature?: string;
  featureDefault?: boolean;
  role?: 'streamer' | 'moderator' | 'signedIn';
  /** Other paths that belong to this entry. A trailing slash matches everything below it. */
  activePaths?: string[];
}

export interface NavPage extends NavEntry {
  href: string;
  terms?: string;
  newTab?: boolean;
  /** Tabs with their own address: found by Quick Jump, not listed in the menu. */
  tabs?: NavPage[];
}

export interface NavGroup extends NavEntry {
  items: NavItem[];
}

export type NavItem = NavPage | NavGroup;

export interface NavSection {
  label: string;
  groups: NavGroup[];
}

const VIEWERS: NavPage = { label: 'Viewers', href: '/community/viewers', icon: Users, role: 'moderator', activePaths: ['/community/viewers/'], terms: 'community users profile' };
const CONNECTED_VIEWERS: NavPage = { label: 'Connected Viewers', href: '/community/connected-viewers', icon: Wifi, role: 'moderator', terms: 'community current users sessions' };
const KNOWN_BOTS: NavPage = { label: 'Known Bots', href: '/community/known-bots', icon: Bot, role: 'moderator', terms: 'community bots' };
const MANAGE_QUOTES: NavPage = { label: 'Manage Quotes', href: '/community/quotes', icon: Quote, feature: 'QuoteSystem', terms: 'community quote edit delete add' };

export const HOME_PAGE: NavPage = { label: 'Home', href: '/', icon: Home, terms: 'dashboard' };
export const GETTING_STARTED_PAGE: NavPage = {
  label: 'Getting Started',
  href: '/getting-started',
  icon: Rocket,
  role: 'streamer',
  terms: 'checklist setup first steps starter packs',
};

export const VIEWER_GROUP: NavGroup = {
  label: 'Viewer Pages',
  icon: Globe,
  items: [
    { label: 'Live Games', href: '/play', icon: Gamepad2, terms: 'play minigames' },
    { label: 'Commands', href: '/commands', icon: Terminal, terms: 'chat commands list' },
    { label: 'Audio Commands', href: '/acommands', icon: Volume2, terms: 'sounds' },
    { label: 'Giveaway', href: '/giveaway', icon: Gift, feature: 'GiveawayFeature' },
    { label: 'Quotes', href: '/quotes', icon: Quote, feature: 'QuoteSystem' },
    { label: 'Song Requests', href: '/songrequests', icon: Music, terms: 'music queue' },
    { label: 'Leaderboards', href: '/leaderboards', icon: Trophy, terms: 'points top games records best scores' },
    {
      label: 'Fishing',
      icon: Fish,
      feature: 'Fishing',
      featureDefault: false,
      items: [
        { label: 'Leaderboard', href: '/fishing/leaderboard', icon: ChartColumn, terms: 'top dex seasons goals' },
        { label: 'Tournaments', href: '/fishing/tournaments', icon: Trophy },
        { label: 'Shop', href: '/fishing/shop', icon: ShoppingCart, role: 'signedIn', terms: 'store' },
        { label: 'My Inventory', href: '/fishing/inventory', icon: Package, role: 'signedIn', terms: 'items loadouts' },
        { label: 'Help Guide', href: '/fishing/help', icon: CircleHelp },
      ],
    },
  ],
};

export const MODERATOR_GROUP: NavGroup = {
  label: 'Moderator',
  icon: Shield,
  items: [VIEWERS, KNOWN_BOTS, CONNECTED_VIEWERS, MANAGE_QUOTES],
};

export const ADMIN_SECTIONS: NavSection[] = [
  {
    label: 'Stream',
    groups: [
      {
        label: 'Overlays & OBS',
        icon: Layers,
        items: [
          { label: 'Overlay Editor', href: '/overlay/editor', icon: Layers, terms: 'widgets layouts alerts' },
          { label: 'Stream Timer', href: '/overlay/timer', icon: Timer, terms: 'countdown subathon' },
          { label: 'Stream Credits', href: '/overlay/credits', icon: Clapperboard, terms: 'end screen outro roll' },
          { label: 'Emote Effects', href: '/overlay/emote-effects', icon: SmilePlus, terms: 'emotes rain explode combo emote wall kappagen seasonal hats' },
          { label: 'Fireworks Queue', href: '/overlay/fireworks-queue', icon: ListOrdered },
          { label: 'Media Library', href: '/tools/media', icon: Images, terms: 'images sounds videos uploads files' },
          { label: 'OBS Connections', href: '/obs/connections', icon: Video, terms: 'websocket' },
        ],
      },
      {
        label: 'Music',
        icon: Music,
        items: [
          { label: 'Music Player', href: '/musicplayer', icon: CirclePlay, newTab: true, terms: 'youtube song requests' },
          {
            label: 'Music Manager',
            href: '/music',
            icon: ListMusic,
            terms: 'playlist playlists song requests',
            activePaths: ['/playlists', '/bannedsongs', '/songcooldowns', '/viewplaylist/'],
            tabs: [
              { label: 'Banned Songs', href: '/bannedsongs', icon: Ban, terms: 'song requests' },
              { label: 'Song Cooldowns', href: '/songcooldowns', icon: Clock, terms: 'song requests' },
            ],
          },
        ],
      },
      {
        label: 'Games',
        icon: Gamepad2,
        items: [
          { label: 'All Games', href: '/games', icon: LayoutDashboard, terms: 'minigames overlay chat pacing' },
          {
            label: 'Overlay Games',
            icon: Layers,
            items: [
              { label: 'Parachute Drop', href: '/games/parachute', icon: ArrowDownToDot, feature: 'DropGames' },
              { label: 'Plinko Bounce', href: '/games/plinko', icon: CircleDot, feature: 'DropGames' },
              { label: 'Balloon Ascent', href: '/games/balloon', icon: Wind, feature: 'DropGames' },
              { label: 'Golf (Chip & Putt)', href: '/games/golf', icon: Flag, feature: 'DropGames' },
              { label: 'Racing', href: '/games/racing', icon: Car, feature: 'DropGames' },
              { label: 'Platforms Roulette', href: '/games/platform', icon: AlignEndHorizontal, feature: 'DropGames' },
              { label: 'Starship Expedition', href: '/games/starship', icon: Rocket, feature: 'DropGames' },
              { label: 'UFO Claw', href: '/games/ufoclaw', icon: Joystick, feature: 'DropGames' },
              { label: 'Wheel Spin', href: '/wheelspin', icon: FerrisWheel, feature: 'WheeledGame' },
            ],
          },
          {
            label: 'Chat Games',
            icon: MessageSquare,
            activePaths: ['/games/chat-settings'],
            items: [
              { label: 'Defuse', href: '/games/chat-settings?game=defuse', icon: Bomb, feature: 'Defuse' },
              { label: 'Heist', href: '/games/chat-settings?game=heist', icon: Landmark, feature: 'Heist' },
              { label: 'Gamble', href: '/games/chat-settings?game=gamble', icon: Dices, feature: 'Gamble' },
              { label: 'Slots', href: '/games/chat-settings?game=slots', icon: Columns3, feature: 'Slots' },
              { label: 'Roulette', href: '/games/chat-settings?game=roulette', icon: RefreshCw, feature: 'Roulette' },
              { label: 'FFA', href: '/games/chat-settings?game=ffa', icon: Trophy, feature: 'FFA' },
              { label: 'Duel', href: '/games/chat-settings?game=duelgame', icon: Swords, feature: 'DuelGame' },
              { label: 'Dice Roll', href: '/games/chat-settings?game=roll', icon: Dice5, feature: 'Roll' },
              { label: 'Steal', href: '/games/chat-settings?game=steal', icon: HandCoins, feature: 'Steal' },
              { label: 'First', href: '/games/chat-settings?game=first', icon: Medal, feature: 'First' },
              { label: 'Raffle Defaults', href: '/games/raffles', icon: Ticket, terms: 'raffle points' },
            ],
          },
          { label: 'Game Night', href: '/games/game-night', icon: Trophy, feature: 'DropGames', terms: 'standings winners competition' },
          { label: 'Themes & Assets', href: '/games/themes', icon: Palette, feature: 'DropGames', terms: 'skins' },
        ],
      },
      {
        label: 'Fishing Admin',
        icon: Fish,
        feature: 'Fishing',
        featureDefault: false,
        items: [
          { label: 'Manage Fish & Shop', href: '/fishing/admin', icon: List, terms: 'tournaments players goals season reset' },
          { label: 'Manage Images', href: '/fishing/imageprocessing', icon: Image },
          { label: 'Balance Analysis', href: '/fishing/balance-analysis', icon: ChartLine },
        ],
      },
      {
        label: 'Giveaways',
        icon: Gift,
        feature: 'GiveawayFeature',
        items: [
          { label: 'Draw Giveaway', href: '/giveaway/draw', icon: Gift, terms: 'drawing winner' },
          { label: 'Giveaway Settings', href: '/giveaway/settings', icon: Settings, terms: 'prize' },
          { label: 'Giveaway History', href: '/giveaway/history', icon: History, terms: 'winners' },
          { label: 'Giveaway Exclusions', href: '/giveaway/exclusions', icon: Ban, terms: 'bots' },
        ],
      },
    ],
  },
  {
    label: 'Chat',
    groups: [
      {
        label: 'Commands',
        icon: Code,
        items: [
          { label: 'Default Commands', href: '/commands/default', icon: Code, terms: 'chat' },
          { label: 'Aliases', href: '/commands/aliases', icon: ArrowLeftRight, feature: 'Alias' },
          { label: 'External Commands', href: '/commands/external', icon: Puzzle, terms: 'chat' },
          { label: 'Action Commands', href: '/actions/commands', icon: Zap, terms: 'chat' },
          { label: 'Keywords', href: '/actions/keywords', icon: Key, activePaths: ['/keywords'], terms: 'chat interactions' },
          { label: 'Audio Commands', href: '/actions/audiocommands', icon: FileAudio, terms: 'sounds' },
          { label: 'Command Cooldowns', href: '/commands/cooldowns', icon: Clock },
        ],
      },
      {
        label: 'Actions',
        icon: Play,
        items: [
          { label: 'Manage Actions', href: '/actions/manage', icon: SlidersHorizontal, terms: 'automation triggers recipes' },
          { label: 'Timers', href: '/actions/timers', icon: Timer, feature: 'AutoTimer', terms: 'automation' },
          { label: 'Counters', href: '/actions/counters', icon: Hash, terms: 'tally value' },
          { label: 'Global Variables', href: '/actions/globalvariables', icon: Database },
          { label: 'Queues', href: '/actions/queues', icon: List, terms: 'automation' },
          { label: 'Action History', href: '/actions/history', icon: History, terms: 'executions errors' },
        ],
      },
    ],
  },
  {
    label: 'Community',
    groups: [
      {
        label: 'Viewers',
        icon: Users,
        items: [
          VIEWERS,
          { label: 'Subscribers', href: '/community/subscribers', icon: BadgeCheck, terms: 'community subs current past months' },
          CONNECTED_VIEWERS,
          { label: 'Follower Sync', href: '/tools/followers', icon: UserCheck, terms: 'community followers resync twitch' },
          { label: 'Raid History', href: '/raidhistory', icon: UserPlus, terms: 'community raids' },
          { label: 'Auto Shoutouts', href: '/community/auto-shoutouts', icon: Megaphone, terms: 'community clips' },
          MANAGE_QUOTES,
          KNOWN_BOTS,
          { label: 'Blacklist', href: '/blacklist', icon: Ban, activePaths: ['/blacklist/'], terms: 'community moderation banned words' },
        ],
      },
      {
        label: 'Points & Rewards',
        icon: Coins,
        items: [
          { label: 'Point Settings', href: '/settings/points', icon: Coins, terms: 'currency' },
          { label: 'Channel Points', href: '/settings/channel-points', icon: Sparkles, terms: 'redeems' },
          { label: 'Loyalty Bonuses', href: '/settings/loyalty-bonuses', icon: Heart },
          { label: 'Raid Rewards', href: '/settings/raidrewards', icon: UserPlus },
        ],
      },
    ],
  },
  {
    label: 'System',
    groups: [
      {
        label: 'Settings',
        icon: Settings,
        items: [
          { label: 'Bot Authentication', href: '/settings/bot-auth', icon: ShieldCheck, role: 'streamer', terms: 'configuration signin twitch account' },
          { label: 'Bot Settings', href: '/settings/app', icon: Settings2, role: 'streamer', terms: 'configuration app features' },
          { label: 'Integrations', href: '/settings/integrations', icon: Puzzle, role: 'streamer', terms: 'configuration discord youtube weather openai' },
          { label: 'Voices', href: '/voices', icon: Mic, feature: 'TTS', terms: 'configuration tts text to speech' },
          { label: 'Themes', href: '/settings/themes', icon: Palette, role: 'streamer', terms: 'configuration color dark light mode' },
          { label: 'Announcements', href: '/settings/announcements', icon: Megaphone, role: 'streamer', terms: 'configuration banner notice' },
        ],
      },
      {
        label: 'Maintenance',
        icon: Wrench,
        items: [
          { label: 'Updates & Logs', href: '/settings/updates', icon: RefreshCcw, terms: 'configuration tools updater' },
          { label: 'Backups', href: '/backups', icon: DatabaseBackup, role: 'streamer', terms: 'configuration tools restore' },
          { label: 'Validation Status', href: '/validation-status', icon: Bug, terms: 'configuration tools problems' },
          { label: 'Websocket Queues', href: '/settings/websockets', icon: Cable, role: 'streamer', terms: 'configuration overlay' },
          { label: 'Usage Analytics', href: '/tools/analytics', icon: ChartColumn, terms: 'configuration tools stats metrics emotes' },
        ],
      },
    ],
  },
];

export function isNavGroup(item: NavItem): item is NavGroup {
  return 'items' in item;
}

function isAllowed(entry: NavEntry, ctx: NavContext): boolean {
  if (entry.feature && !ctx.isFeatureEnabled(entry.feature, entry.featureDefault ?? true)) return false;
  if (entry.role === 'streamer') return ctx.isStreamer;
  if (entry.role === 'moderator') return ctx.isModeratorOrStreamer;
  if (entry.role === 'signedIn') return ctx.isAuthenticated;
  return true;
}

export function visibleItems(items: NavItem[], ctx: NavContext): NavItem[] {
  return items.flatMap((item): NavItem[] => {
    if (!isAllowed(item, ctx)) return [];
    if (!isNavGroup(item)) return [item];
    const children = visibleItems(item.items, ctx);
    return children.length > 0 ? [{ ...item, items: children }] : [];
  });
}

export function isActive(item: NavItem, pathname: string, search: string): boolean {
  if (item.activePaths?.some((path) => (path.endsWith('/') ? pathname.startsWith(path) : pathname === path))) return true;
  if (isNavGroup(item)) return item.items.some((child) => isActive(child, pathname, search));
  return item.href.includes('?') ? `${pathname}${search}`.toLowerCase() === item.href : pathname === item.href;
}

export interface NavSearchResult {
  title: string;
  href: string;
  /** Menu path shown under the result, e.g. "Games > Chat Games". */
  path: string;
  newTab: boolean;
}

const MAX_PAGE_RESULTS = 10;

function listPages(items: NavItem[], path: string[]): { page: NavPage; path: string }[] {
  return items.flatMap((item) =>
    isNavGroup(item)
      ? listPages(item.items, [...path, item.label])
      : [{ page: item, path: path.join(' > ') }, ...listPages(item.tabs ?? [], [...path, item.label])]
  );
}

export function searchNavPages(query: string, ctx: NavContext): NavSearchResult[] {
  const clean = query.trim().toLowerCase();
  const words = clean.split(/\s+/).filter(Boolean);
  if (words.length === 0) return [];

  const rank = (title: string) => {
    const lower = title.toLowerCase();
    return lower.startsWith(clean) ? 0 : lower.includes(clean) ? 1 : 2;
  };
  const menu = [HOME_PAGE, GETTING_STARTED_PAGE, ...ADMIN_SECTIONS.flatMap((section) => section.groups), VIEWER_GROUP];

  return listPages(visibleItems(menu, ctx), [])
    .filter(({ page, path }) => {
      const haystack = `${page.label} ${path} ${page.href} ${page.terms ?? ''}`.toLowerCase();
      return words.every((word) => haystack.includes(word));
    })
    .map(({ page, path }) => ({ title: page.label, href: page.href, path, newTab: page.newTab ?? false }))
    .sort((a, b) => rank(a.title) - rank(b.title) || a.title.localeCompare(b.title))
    .slice(0, MAX_PAGE_RESULTS);
}
