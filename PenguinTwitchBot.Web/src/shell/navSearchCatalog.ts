export interface NavGameItem {
  label: string;
  href: string;
  featureKey: string;
}

export const OVERLAY_GAME_NAV_ITEMS: NavGameItem[] = [
  { label: 'Parachute Drop', href: '/games/parachute', featureKey: 'DropGames' },
  { label: 'Plinko Bounce', href: '/games/plinko', featureKey: 'DropGames' },
  { label: 'Balloon Ascent', href: '/games/balloon', featureKey: 'DropGames' },
  { label: 'Golf (Chip & Putt)', href: '/games/golf', featureKey: 'DropGames' },
  { label: 'Racing', href: '/games/racing', featureKey: 'DropGames' },
  { label: 'Platforms Roulette', href: '/games/platform', featureKey: 'DropGames' },
  { label: 'Starship Expedition', href: '/games/starship', featureKey: 'DropGames' },
  { label: 'UFO Claw', href: '/games/ufoclaw', featureKey: 'DropGames' },
  { label: 'Wheel Spin', href: '/wheelspin', featureKey: 'WheeledGame' },
];

export const CHAT_GAME_NAV_ITEMS: NavGameItem[] = [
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

export interface NavSearchPage {
  title: string;
  href: string;
  /** Menu path shown under the result, e.g. "Configuration > Tools". */
  path: string;
  terms?: string;
  feature?: [key: string, defaultValue: boolean];
  streamerOnly?: boolean;
}

export interface NavSearchContext {
  isStreamer: boolean;
  isFeatureEnabled: (key: string, defaultValue?: boolean) => boolean;
}

const page = (title: string, href: string, path: string, extra: Partial<NavSearchPage> = {}): NavSearchPage => ({
  title,
  href,
  path,
  ...extra,
});

export const NAV_SEARCH_PAGES: NavSearchPage[] = [
  page('Home', '/', 'Viewer Pages', { terms: 'dashboard' }),
  page('Getting Started', '/getting-started', 'Admin', { terms: 'checklist setup first steps starter packs', streamerOnly: true }),
  page('Live Games', '/play', 'Viewer Pages', { terms: 'play minigames' }),
  page('Commands', '/commands', 'Viewer Pages', { terms: 'chat commands list' }),
  page('Audio Commands', '/acommands', 'Viewer Pages', { terms: 'sounds' }),
  page('Giveaway', '/giveaway', 'Viewer Pages', { feature: ['GiveawayFeature', true] }),
  page('Quotes', '/quotes', 'Viewer Pages', { feature: ['QuoteSystem', true] }),
  page('Song Requests', '/songrequests', 'Viewer Pages', { terms: 'music queue' }),
  page('Leaderboards', '/leaderboards', 'Viewer Pages', { terms: 'points top' }),
  page('Leaderboard', '/fishing/leaderboard', 'Fishing', { terms: 'fishing top dex', feature: ['Fishing', false] }),
  page('Tournaments', '/fishing/tournaments', 'Fishing', { terms: 'fishing tournament', feature: ['Fishing', false] }),
  page('Shop', '/fishing/shop', 'Fishing', { terms: 'fishing store', feature: ['Fishing', false] }),
  page('My Inventory', '/fishing/inventory', 'Fishing', { terms: 'fishing items loadouts', feature: ['Fishing', false] }),
  page('Help Guide', '/fishing/help', 'Fishing', { terms: 'fishing guide', feature: ['Fishing', false] }),

  page('Raid History', '/raidhistory', 'Stream Tools'),
  page('Music Player', '/musicplayer', 'Stream Tools', { terms: 'music youtube' }),
  page('Music Manager', '/music', 'Stream Tools', { terms: 'music playlist playlists song requests' }),
  page('Banned Songs', '/bannedsongs', 'Stream Tools > Music Manager', { terms: 'music banned song requests' }),
  page('Song Cooldowns', '/songcooldowns', 'Stream Tools > Music Manager', { terms: 'music cooldown song requests' }),
  page('Overlay Editor', '/overlay/editor', 'Stream Tools', { terms: 'overlay' }),
  page('Fireworks Queue', '/overlay/fireworks-queue', 'Stream Tools', { terms: 'overlay fireworks' }),
  page('Emote Effects', '/overlay/emote-effects', 'Stream Tools', { terms: 'overlay emotes rain explode combo emote wall kappagen seasonal hats' }),
  page('Stream Timer', '/overlay/timer', 'Stream Tools', { terms: 'overlay timer countdown' }),
  page('Stream Credits', '/overlay/credits', 'Stream Tools', { terms: 'overlay credits end screen outro roll' }),

  page('All Games', '/games', 'Games', { terms: 'minigames overlay chat' }),
  ...OVERLAY_GAME_NAV_ITEMS.map((g) => page(g.label, g.href, 'Games > Overlay Games', { feature: [g.featureKey, true] })),
  ...CHAT_GAME_NAV_ITEMS.map((g) => page(g.label, g.href, 'Games > Chat Games', { feature: [g.featureKey, true] })),
  page('Raffle Defaults', '/games/raffles', 'Games > Chat Games', { terms: 'raffle points' }),
  page('Themes & Assets', '/games/themes', 'Games', { terms: 'themes skins assets', feature: ['DropGames', true] }),

  page('Default Commands', '/commands/default', 'Commands', { terms: 'chat commands' }),
  page('Aliases', '/commands/aliases', 'Commands', { terms: 'alias', feature: ['Alias', true] }),
  page('External Commands', '/commands/external', 'Commands', { terms: 'chat commands' }),
  page('Action Commands', '/actions/commands', 'Commands', { terms: 'chat commands' }),
  page('Keywords', '/actions/keywords', 'Commands', { terms: 'chat interactions' }),
  page('Audio Commands', '/actions/audiocommands', 'Commands', { terms: 'sounds' }),
  page('Command Cooldowns', '/commands/cooldowns', 'Commands', { terms: 'cooldown' }),

  page('Manage Actions', '/actions/manage', 'Actions', { terms: 'automation' }),
  page('Timers', '/actions/timers', 'Actions', { terms: 'automation timers', feature: ['AutoTimer', true] }),
  page('Counters', '/actions/counters', 'Actions', { terms: 'counter tally value' }),
  page('Global Variables', '/actions/globalvariables', 'Actions', { terms: 'variables' }),
  page('Queues', '/actions/queues', 'Actions', { terms: 'automation' }),
  page('History', '/actions/history', 'Actions', { terms: 'action history executions' }),

  page('Viewers', '/community/viewers', 'Community'),
  page('Subscribers', '/community/subscribers', 'Community', { terms: 'subs current past months' }),
  page('Connected Viewers', '/community/connected-viewers', 'Community', { terms: 'current users sessions' }),
  page('Auto Shoutouts', '/community/auto-shoutouts', 'Community', { terms: 'shoutouts' }),
  page('Known Bots', '/community/known-bots', 'Community', { terms: 'bots' }),
  page('Manage Quotes', '/community/quotes', 'Community', { terms: 'quote edit delete add', feature: ['QuoteSystem', true] }),
  page('Blacklist', '/blacklist', 'Community', { terms: 'moderation' }),

  page('Viewer Giveaway Page', '/giveaway', 'Giveaways', { terms: 'giveaway public', feature: ['GiveawayFeature', true] }),
  page('Draw Giveaway', '/giveaway/draw', 'Giveaways', { terms: 'drawing', feature: ['GiveawayFeature', true] }),
  page('Giveaway Settings', '/giveaway/settings', 'Giveaways', { feature: ['GiveawayFeature', true] }),
  page('Giveaway History', '/giveaway/history', 'Giveaways', { feature: ['GiveawayFeature', true] }),
  page('Giveaway Exclusions', '/giveaway/exclusions', 'Giveaways', { terms: 'bots', feature: ['GiveawayFeature', true] }),

  page('Bot Authentication', '/settings/bot-auth', 'Configuration > Settings', { terms: 'auth signin', streamerOnly: true }),
  page('Bot Settings', '/settings/app', 'Configuration > Settings', { terms: 'app settings', streamerOnly: true }),
  page('Announcements', '/settings/announcements', 'Configuration > Settings', { terms: 'banner notice', streamerOnly: true }),
  page('Themes', '/settings/themes', 'Configuration > Settings', { terms: 'theme color dark light mode', streamerOnly: true }),
  page('Websocket Queues', '/settings/websockets', 'Configuration > Settings', { terms: 'websocket overlay queue', streamerOnly: true }),
  page('Integrations', '/settings/integrations', 'Configuration > Settings', { streamerOnly: true }),
  page('Voices', '/voices', 'Configuration > Settings', { terms: 'tts', feature: ['TTS', true] }),
  page('Media Library', '/tools/media', 'Configuration > Tools', { terms: 'media images uploads files' }),
  page('Follower Sync', '/tools/followers', 'Configuration > Tools', { terms: 'followers resync twitch' }),
  page('Updates & Logs', '/settings/updates', 'Configuration > Tools', { terms: 'updates logs updater' }),
  page('Backups', '/backups', 'Configuration > Tools', { terms: 'backup restore', streamerOnly: true }),
  page('Validation Status', '/validation-status', 'Configuration > Tools', { terms: 'validation' }),
  page('Usage Analytics', '/tools/analytics', 'Configuration > Tools', { terms: 'analytics usage stats metrics emotes' }),
  page('Channel Points', '/settings/channel-points', 'Configuration > Points & Rewards', { terms: 'rewards' }),
  page('Loyalty Bonuses', '/settings/loyalty-bonuses', 'Configuration > Points & Rewards', { terms: 'points rewards' }),
  page('Point Settings', '/settings/points', 'Configuration > Points & Rewards', { terms: 'points' }),
  page('Raid Rewards', '/settings/raidrewards', 'Configuration > Points & Rewards', { terms: 'points raid' }),
  page('OBS Connections', '/obs/connections', 'Configuration', { terms: 'obs' }),

  page('Manage Fish & Shop', '/fishing/admin', 'Fishing Admin', { terms: 'fishing shop', feature: ['Fishing', false] }),
  page('Manage Images', '/fishing/imageprocessing', 'Fishing Admin', { terms: 'fishing images', feature: ['Fishing', false] }),
  page('Balance Analysis', '/fishing/balance-analysis', 'Fishing Admin', { terms: 'fishing balance', feature: ['Fishing', false] }),
];

const MAX_PAGE_RESULTS = 10;

export function searchNavPages(query: string, ctx: NavSearchContext): NavSearchPage[] {
  const clean = query.trim().toLowerCase();
  const words = clean.split(/\s+/).filter(Boolean);
  if (words.length === 0) return [];

  const rank = (p: NavSearchPage) => {
    const title = p.title.toLowerCase();
    return title.startsWith(clean) ? 0 : title.includes(clean) ? 1 : 2;
  };

  return NAV_SEARCH_PAGES.filter((p) => (!p.streamerOnly || ctx.isStreamer) && (!p.feature || ctx.isFeatureEnabled(p.feature[0], p.feature[1])))
    .filter((p) => {
      const haystack = `${p.title} ${p.path} ${p.href} ${p.terms ?? ''}`.toLowerCase();
      return words.every((w) => haystack.includes(w));
    })
    .sort((a, b) => rank(a) - rank(b) || a.title.localeCompare(b.title))
    .slice(0, MAX_PAGE_RESULTS);
}
