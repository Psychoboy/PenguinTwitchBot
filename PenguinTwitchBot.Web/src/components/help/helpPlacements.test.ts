/// <reference types="vite/client" />
import { describe, expect, it } from 'vitest';
import helpTopics from '../../../../PenguinTwitchBot/wwwroot/help/topics.json';

const sources = import.meta.glob('../../pages/admin/**/*.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

const PLACEMENTS: [string, string][] = [
  ['accounts/BotAuthPage.tsx', 'helpTopic="bot-auth"'],
  ['overlay/EmoteEffectsPage.tsx', 'helpTopic="emote-effects"'],
  ['accounts/IntegrationSettingsPage.tsx', 'helpTopic="integrations"'],
  ['actions/ActionHistoryPage.tsx', 'helpTopic="action-history"'],
  ['actions/CountersPage.tsx', 'helpTopic="counters"'],
  ['actions/GlobalVariablesPage.tsx', 'helpTopic="global-variables"'],
  ['actions/QueuesPage.tsx', 'helpTopic="action-queues"'],
  ['actions/TimersPage.tsx', 'helpTopic="manage-timers"'],
  ['actions/manage/ManageActionsPage.tsx', 'helpTopic="manage-actions"'],
  ['app/AppSettingsPage.tsx', 'helpTopic="app-settings"'],
  ['commands/ActionCommandsPage.tsx', 'helpTopic="action-commands"'],
  ['commands/AliasesPage.tsx', 'helpTopic="aliases"'],
  ['commands/AudioCommandsAdminPage.tsx', 'helpTopic="audio-commands"'],
  ['commands/CommandCooldownsPage.tsx', 'helpTopic="command-cooldowns"'],
  ['commands/DefaultCommandsPage.tsx', 'helpTopic="default-commands"'],
  ['commands/ExternalCommandsPage.tsx', 'helpTopic="external-commands"'],
  ['commands/KeywordsPage.tsx', 'helpTopic="action-keywords"'],
  ['community/AutoShoutoutsPage.tsx', 'helpTopic="auto-shoutouts"'],
  ['community/BlacklistPage.tsx', 'helpTopic="blacklist"'],
  ['community/ConnectedViewersPage.tsx', 'helpTopic="connected-viewers"'],
  ['community/KnownBotsPage.tsx', 'helpTopic="known-bots"'],
  ['community/RaidHistoryPage.tsx', 'helpTopic="raid-history"'],
  ['community/ViewersPage.tsx', 'helpTopic="viewers"'],
  ['fishing/FishingAdminPage.tsx', 'helpTopic="fishing-admin"'],
  ['fishing/FishingBalanceAnalysisPage.tsx', 'helpTopic="fishing-balance"'],
  ['fishing/ImageProcessingPage.tsx', 'helpTopic="image-processing"'],
  ['games/BalloonAscentPage.tsx', 'helpTopic="balloon-game"'],
  ['games/ChatGameSettingsPage.tsx', 'helpTopic="game-settings"'],
  ['games/ChatGameSettingsPage.tsx', "helpTopic={data.helpTopic ?? 'game-settings'}"],
  ['games/PlatformRoulettePage.tsx', 'helpTopic="platform-game"'],
  ['games/GameThemesPage.tsx', 'helpTopic="game-themes"'],
  ['games/GamesHubPage.tsx', 'helpTopic="games-hub"'],
  ['games/GolfGamePage.tsx', 'helpTopic="golf-game"'],
  ['games/ParachuteDropPage.tsx', 'helpTopic="parachute-game"'],
  ['games/PlinkoBouncePage.tsx', 'helpTopic="plinko-game"'],
  ['games/RacingGamePage.tsx', 'helpTopic="racing-game"'],
  ['games/StarshipExpeditionPage.tsx', 'helpTopic="starship-game"'],
  ['games/UfoClawPage.tsx', 'helpTopic="ufoclaw"'],
  ['games/shared/OverlayGameLayout.tsx', 'helpTopic={helpTopic}'],
  ['giveaway/GiveawayDrawPage.tsx', 'helpTopic="giveaway-draw"'],
  ['giveaway/GiveawayExclusionsPage.tsx', 'helpTopic="giveaway-exclusions"'],
  ['giveaway/GiveawayHistoryPage.tsx', 'helpTopic="giveaway-history"'],
  ['giveaway/GiveawaySettingsPage.tsx', 'helpTopic="giveaway-settings"'],
  ['maintenance/BackupsPage.tsx', 'helpTopic="backups"'],
  ['maintenance/UpdatesLogsPage.tsx', 'helpTopic="updates-logs"'],
  ['music/MusicManagerPage.tsx', "queue: 'playlists', banned: 'banned-songs', cooldowns: 'song-cooldowns'"],
  ['music/MusicPlayerPage.tsx', 'helpTopic="music-player"'],
  ['operations/ObsConnectionsPage.tsx', 'helpTopic="obs-connections"'],
  ['operations/ValidationStatusPage.tsx', 'helpTopic="validation-status"'],
  ['operations/WebSocketSettingsPage.tsx', 'helpTopic="websocket-settings"'],
  ['overlay/CreditsPage.tsx', 'helpTopic="credits"'],
  ['overlay/OverlayEditorPage.tsx', 'topic="overlay-editor"'],
  ['overlay/StreamTimerPage.tsx', 'helpTopic="stream-timer"'],
  ['overlay/UfoClawWidgetSettingsPanel.tsx', 'topic="ufoclaw"'],
  ['settings/ChannelPointsPage.tsx', 'helpTopic="channel-points"'],
  ['settings/LoyaltyBonusesPage.tsx', 'helpTopic="loyalty-bonuses"'],
  ['settings/RaidRewardsPage.tsx', 'helpTopic="raid-rewards"'],
  ['settings/VoicesPage.tsx', 'helpTopic="voices"'],
  ['settings/points/PointSettingsPage.tsx', 'helpTopic="point-settings"'],
  ['themes/ThemeSettingsPage.tsx', 'helpTopic="themes"'],
  ['wheel/WheelSpinPage.tsx', 'helpTopic="wheelspin"'],
  ['analytics/UsageAnalyticsPage.tsx', 'helpTopic="usage-analytics"'],
  ['community/ManageQuotesPage.tsx', 'helpTopic="manage-quotes"'],
  ['community/SubscribersPage.tsx', 'helpTopic="subscribers"'],
  ['games/RaffleDefaultsPage.tsx', 'helpTopic="raffle-defaults"'],
  ['music/ViewPlaylistPage.tsx', 'helpTopic="playlists"'],
  ['operations/FollowerSyncPage.tsx', 'helpTopic="follower-sync"'],
  ['overlay/FireworksQueuePage.tsx', 'helpTopic="fireworks-queue"'],
  ['settings/AnnouncementsPage.tsx', 'helpTopic="announcements"'],
  ['tools/MediaManagerPage.tsx', 'helpTopic="media-library"'],
  ['community/ViewerProfilePage.tsx', '<HelpButton topic="viewers" />'],
];

describe('help placements', () => {
  it.each(PLACEMENTS)('%s wires %s', (file, marker) => {
    const source = sources[`../../pages/admin/${file}`];
    expect(source, `${file} not found`).toBeDefined();
    expect(source).toContain(marker);
  });

  it('only uses topics that exist', () => {
    const ids = new Set(helpTopics.map((topic) => topic.id));
    const used = Object.values(sources).flatMap((source) => [...source.matchAll(/(?:helpTopic|topic)="([\w-]+)"/g)].map((m) => m[1]));
    expect(used.length).toBeGreaterThan(50);
    expect(used.filter((id) => !ids.has(id))).toEqual([]);
  });
});
