/// <reference types="vite/client" />
import { describe, expect, it } from 'vitest';

const sources = import.meta.glob('../../pages/admin/**/*.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

const PLACEMENTS: [string, string][] = [
  ['accounts/BotAuthPage.tsx', 'topic="bot-auth"'],
  ['overlay/EmoteEffectsPage.tsx', 'topic="emote-effects"'],
  ['accounts/IntegrationSettingsPage.tsx', 'topic="integrations"'],
  ['actions/ActionHistoryPage.tsx', 'topic="action-history"'],
  ['actions/CountersPage.tsx', 'topic="counters"'],
  ['actions/GlobalVariablesPage.tsx', 'topic="global-variables"'],
  ['actions/QueuesPage.tsx', 'topic="action-queues"'],
  ['actions/TimersPage.tsx', 'topic="manage-timers"'],
  ['actions/manage/ManageActionsPage.tsx', 'topic="manage-actions"'],
  ['app/AppSettingsPage.tsx', 'topic="app-settings"'],
  ['commands/ActionCommandsPage.tsx', 'topic="action-commands"'],
  ['commands/AliasesPage.tsx', 'topic="aliases"'],
  ['commands/AudioCommandsAdminPage.tsx', 'topic="audio-commands"'],
  ['commands/CommandCooldownsPage.tsx', 'topic="command-cooldowns"'],
  ['commands/DefaultCommandsPage.tsx', 'topic="default-commands"'],
  ['commands/ExternalCommandsPage.tsx', 'topic="external-commands"'],
  ['commands/KeywordsPage.tsx', 'topic="action-keywords"'],
  ['community/AutoShoutoutsPage.tsx', 'topic="auto-shoutouts"'],
  ['community/BlacklistPage.tsx', 'topic="blacklist"'],
  ['community/ConnectedViewersPage.tsx', 'topic="connected-viewers"'],
  ['community/KnownBotsPage.tsx', 'topic="known-bots"'],
  ['community/RaidHistoryPage.tsx', 'topic="raid-history"'],
  ['community/ViewersPage.tsx', 'topic="viewers"'],
  ['fishing/FishingAdminPage.tsx', 'topic="fishing-admin"'],
  ['fishing/FishingBalanceAnalysisPage.tsx', 'topic="fishing-balance"'],
  ['fishing/ImageProcessingPage.tsx', 'topic="image-processing"'],
  ['games/BalloonAscentPage.tsx', 'helpTopic="balloon-game"'],
  ['games/ChatGameSettingsPage.tsx', 'topic="game-settings"'],
  ['games/ChatGameSettingsPage.tsx', "topic={data.helpTopic ?? 'game-settings'}"],
  ['games/PlatformRoulettePage.tsx', 'helpTopic="platform-game"'],
  ['games/GameThemesPage.tsx', 'topic="game-themes"'],
  ['games/GamesHubPage.tsx', 'topic="games-hub"'],
  ['games/GolfGamePage.tsx', 'helpTopic="golf-game"'],
  ['games/ParachuteDropPage.tsx', 'helpTopic="parachute-game"'],
  ['games/PlinkoBouncePage.tsx', 'helpTopic="plinko-game"'],
  ['games/RacingGamePage.tsx', 'helpTopic="racing-game"'],
  ['games/StarshipExpeditionPage.tsx', 'helpTopic="starship-game"'],
  ['games/UfoClawPage.tsx', 'helpTopic="ufoclaw"'],
  ['games/shared/OverlayGameLayout.tsx', '<HelpButton topic={helpTopic} />'],
  ['giveaway/GiveawayDrawPage.tsx', 'topic="giveaway-draw"'],
  ['giveaway/GiveawayExclusionsPage.tsx', 'topic="giveaway-exclusions"'],
  ['giveaway/GiveawayHistoryPage.tsx', 'topic="giveaway-history"'],
  ['giveaway/GiveawaySettingsPage.tsx', 'topic="giveaway-settings"'],
  ['maintenance/BackupsPage.tsx', 'topic="backups"'],
  ['maintenance/UpdatesLogsPage.tsx', 'topic="updates-logs"'],
  ['music/MusicManagerPage.tsx', "queue: 'playlists', banned: 'banned-songs', cooldowns: 'song-cooldowns'"],
  ['music/MusicPlayerPage.tsx', 'topic="music-player"'],
  ['operations/ObsConnectionsPage.tsx', 'topic="obs-connections"'],
  ['operations/ValidationStatusPage.tsx', 'topic="validation-status"'],
  ['operations/WebSocketSettingsPage.tsx', 'topic="websocket-settings"'],
  ['overlay/CreditsPage.tsx', 'topic="credits"'],
  ['overlay/OverlayEditorPage.tsx', 'topic="overlay-editor"'],
  ['overlay/StreamTimerPage.tsx', 'topic="stream-timer"'],
  ['overlay/UfoClawWidgetSettingsPanel.tsx', 'topic="ufoclaw"'],
  ['settings/ChannelPointsPage.tsx', 'topic="channel-points"'],
  ['settings/LoyaltyBonusesPage.tsx', 'topic="loyalty-bonuses"'],
  ['settings/RaidRewardsPage.tsx', 'topic="raid-rewards"'],
  ['settings/VoicesPage.tsx', 'topic="voices"'],
  ['settings/points/PointSettingsPage.tsx', 'topic="point-settings"'],
  ['themes/ThemeSettingsPage.tsx', 'topic="themes"'],
  ['wheel/WheelSpinPage.tsx', 'helpTopic="wheelspin"'],
];

describe('help placements', () => {
  it.each(PLACEMENTS)('%s wires %s', (file, marker) => {
    const source = sources[`../../pages/admin/${file}`];
    expect(source, `${file} not found`).toBeDefined();
    expect(source).toContain(marker);
  });
});
