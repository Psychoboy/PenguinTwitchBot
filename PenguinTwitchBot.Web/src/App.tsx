import { lazy, Suspense, useEffect } from 'react';
import { Center, Loader } from '@mantine/core';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { PageViewReporter } from './components/PageViewReporter';
import { BrowserRouter, Route, Routes, useLocation } from 'react-router-dom';
import { SignalRProvider, useSignalR } from './realtime/SignalRProvider';
import { AppShellLayout } from './shell/AppShellLayout';
import { PtbThemeProvider } from './theme/ThemeProvider';

const HomePage = lazy(() =>
  import('./pages/home/HomePage').then((m) => ({ default: m.HomePage }))
);
const GettingStartedPage = lazy(() =>
  import('./pages/admin/gettingStarted/GettingStartedPage').then((m) => ({ default: m.GettingStartedPage }))
);
const NotFoundPage = lazy(() =>
  import('./pages/NotFoundPage').then((m) => ({ default: m.NotFoundPage }))
);
const CommandsPage = lazy(() =>
  import('./pages/viewer/CommandsPage').then((m) => ({ default: m.CommandsPage }))
);
const AudioCommandsPage = lazy(() =>
  import('./pages/viewer/AudioCommandsPage').then((m) => ({ default: m.AudioCommandsPage }))
);
const QuotesPage = lazy(() =>
  import('./pages/viewer/QuotesPage').then((m) => ({ default: m.QuotesPage }))
);
const LeaderboardsPage = lazy(() =>
  import('./pages/viewer/LeaderboardsPage').then((m) => ({ default: m.LeaderboardsPage }))
);
const SongRequestsPage = lazy(() =>
  import('./pages/viewer/SongRequestsPage').then((m) => ({ default: m.SongRequestsPage }))
);
const GiveawayPage = lazy(() =>
  import('./pages/viewer/GiveawayPage').then((m) => ({ default: m.GiveawayPage }))
);
const LiveGamesPage = lazy(() =>
  import('./pages/viewer/LiveGamesPage').then((m) => ({ default: m.LiveGamesPage }))
);
const FishingLeaderboardPage = lazy(() =>
  import('./pages/fishing/FishingLeaderboardPage').then((m) => ({ default: m.FishingLeaderboardPage }))
);
const FishingTournamentsPage = lazy(() =>
  import('./pages/fishing/FishingTournamentsPage').then((m) => ({ default: m.FishingTournamentsPage }))
);
const FishingHelpPage = lazy(() =>
  import('./pages/fishing/FishingHelpPage').then((m) => ({ default: m.FishingHelpPage }))
);
const FishingShopPage = lazy(() =>
  import('./pages/fishing/FishingShopPage').then((m) => ({ default: m.FishingShopPage }))
);
const FishingInventoryPage = lazy(() =>
  import('./pages/fishing/FishingInventoryPage').then((m) => ({ default: m.FishingInventoryPage }))
);
const MusicManagerPage = lazy(() =>
  import('./pages/admin/music/MusicManagerPage').then((m) => ({ default: m.MusicManagerPage }))
);
const ViewPlaylistPage = lazy(() =>
  import('./pages/admin/music/ViewPlaylistPage').then((m) => ({ default: m.ViewPlaylistPage }))
);
const MusicPlayerPage = lazy(() =>
  import('./pages/admin/music/MusicPlayerPage').then((m) => ({ default: m.MusicPlayerPage }))
);
const StreamTimerPage = lazy(() =>
  import('./pages/admin/overlay/StreamTimerPage').then((m) => ({ default: m.StreamTimerPage }))
);
const FireworksQueuePage = lazy(() =>
  import('./pages/admin/overlay/FireworksQueuePage').then((m) => ({ default: m.FireworksQueuePage }))
);
const OverlayEditorPage = lazy(() =>
  import('./pages/admin/overlay/OverlayEditorPage').then((m) => ({ default: m.OverlayEditorPage }))
);
const CreditsPage = lazy(() =>
  import('./pages/admin/overlay/CreditsPage').then((m) => ({ default: m.CreditsPage }))
);
const GiveawayDrawPage = lazy(() =>
  import('./pages/admin/giveaway/GiveawayDrawPage').then((m) => ({ default: m.GiveawayDrawPage }))
);
const GiveawaySettingsPage = lazy(() =>
  import('./pages/admin/giveaway/GiveawaySettingsPage').then((m) => ({ default: m.GiveawaySettingsPage }))
);
const GiveawayHistoryPage = lazy(() =>
  import('./pages/admin/giveaway/GiveawayHistoryPage').then((m) => ({ default: m.GiveawayHistoryPage }))
);
const GiveawayExclusionsPage = lazy(() =>
  import('./pages/admin/giveaway/GiveawayExclusionsPage').then((m) => ({ default: m.GiveawayExclusionsPage }))
);
const WheelSpinPage = lazy(() =>
  import('./pages/admin/wheel/WheelSpinPage').then((m) => ({ default: m.WheelSpinPage }))
);
const DefaultCommandsPage = lazy(() =>
  import('./pages/admin/commands/DefaultCommandsPage').then((m) => ({ default: m.DefaultCommandsPage }))
);
const AliasesPage = lazy(() =>
  import('./pages/admin/commands/AliasesPage').then((m) => ({ default: m.AliasesPage }))
);
const ExternalCommandsPage = lazy(() =>
  import('./pages/admin/commands/ExternalCommandsPage').then((m) => ({ default: m.ExternalCommandsPage }))
);
const ActionCommandsPage = lazy(() =>
  import('./pages/admin/commands/ActionCommandsPage').then((m) => ({ default: m.ActionCommandsPage }))
);
const KeywordsPage = lazy(() =>
  import('./pages/admin/commands/KeywordsPage').then((m) => ({ default: m.KeywordsPage }))
);
const AudioCommandsAdminPage = lazy(() =>
  import('./pages/admin/commands/AudioCommandsAdminPage').then((m) => ({ default: m.AudioCommandsAdminPage }))
);
const CommandCooldownsPage = lazy(() =>
  import('./pages/admin/commands/CommandCooldownsPage').then((m) => ({ default: m.CommandCooldownsPage }))
);
const TimersPage = lazy(() =>
  import('./pages/admin/actions/TimersPage').then((m) => ({ default: m.TimersPage }))
);
const CountersPage = lazy(() =>
  import('./pages/admin/actions/CountersPage').then((m) => ({ default: m.CountersPage }))
);
const GlobalVariablesPage = lazy(() =>
  import('./pages/admin/actions/GlobalVariablesPage').then((m) => ({ default: m.GlobalVariablesPage }))
);
const QueuesPage = lazy(() =>
  import('./pages/admin/actions/QueuesPage').then((m) => ({ default: m.QueuesPage }))
);
const ActionHistoryPage = lazy(() =>
  import('./pages/admin/actions/ActionHistoryPage').then((m) => ({ default: m.ActionHistoryPage }))
);
const ManageActionsPage = lazy(() =>
  import('./pages/admin/actions/manage/ManageActionsPage').then((m) => ({ default: m.ManageActionsPage }))
);
const MediaManagerPage = lazy(() =>
  import('./pages/admin/tools/MediaManagerPage').then((m) => ({ default: m.MediaManagerPage }))
);
const GamesHubPage = lazy(() =>
  import('./pages/admin/games/GamesHubPage').then((m) => ({ default: m.GamesHubPage }))
);
const ChatGameSettingsPage = lazy(() =>
  import('./pages/admin/games/ChatGameSettingsPage').then((m) => ({ default: m.ChatGameSettingsPage }))
);
const RaffleDefaultsPage = lazy(() =>
  import('./pages/admin/games/RaffleDefaultsPage').then((m) => ({ default: m.RaffleDefaultsPage }))
);
const GameThemesPage = lazy(() =>
  import('./pages/admin/games/GameThemesPage').then((m) => ({ default: m.GameThemesPage }))
);
const ParachuteDropPage = lazy(() =>
  import('./pages/admin/games/ParachuteDropPage').then((m) => ({ default: m.ParachuteDropPage }))
);
const PlinkoBouncePage = lazy(() =>
  import('./pages/admin/games/PlinkoBouncePage').then((m) => ({ default: m.PlinkoBouncePage }))
);
const BalloonAscentPage = lazy(() =>
  import('./pages/admin/games/BalloonAscentPage').then((m) => ({ default: m.BalloonAscentPage }))
);
const CurlingGamePage = lazy(() =>
  import('./pages/admin/games/CurlingGamePage').then((m) => ({ default: m.CurlingGamePage }))
);
const PlatformRoulettePage = lazy(() =>
  import('./pages/admin/games/PlatformRoulettePage').then((m) => ({ default: m.PlatformRoulettePage }))
);
const GolfGamePage = lazy(() =>
  import('./pages/admin/games/GolfGamePage').then((m) => ({ default: m.GolfGamePage }))
);
const RacingGamePage = lazy(() =>
  import('./pages/admin/games/RacingGamePage').then((m) => ({ default: m.RacingGamePage }))
);
const UfoClawPage = lazy(() =>
  import('./pages/admin/games/UfoClawPage').then((m) => ({ default: m.UfoClawPage }))
);
const StarshipExpeditionPage = lazy(() =>
  import('./pages/admin/games/StarshipExpeditionPage').then((m) => ({ default: m.StarshipExpeditionPage }))
);
const FishingAdminPage = lazy(() =>
  import('./pages/admin/fishing/FishingAdminPage').then((m) => ({ default: m.FishingAdminPage }))
);
const FishingBalanceAnalysisPage = lazy(() =>
  import('./pages/admin/fishing/FishingBalanceAnalysisPage').then((m) => ({
    default: m.FishingBalanceAnalysisPage,
  }))
);
const ImageProcessingPage = lazy(() =>
  import('./pages/admin/fishing/ImageProcessingPage').then((m) => ({
    default: m.ImageProcessingPage,
  }))
);
const RaidHistoryPage = lazy(() =>
  import('./pages/admin/community/RaidHistoryPage').then((m) => ({ default: m.RaidHistoryPage }))
);
const AutoShoutoutsPage = lazy(() =>
  import('./pages/admin/community/AutoShoutoutsPage').then((m) => ({ default: m.AutoShoutoutsPage }))
);
const BlacklistPage = lazy(() =>
  import('./pages/admin/community/BlacklistPage').then((m) => ({ default: m.BlacklistPage }))
);
const ChannelPointsPage = lazy(() =>
  import('./pages/admin/settings/ChannelPointsPage').then((m) => ({ default: m.ChannelPointsPage }))
);
const VoicesPage = lazy(() =>
  import('./pages/admin/settings/VoicesPage').then((m) => ({ default: m.VoicesPage }))
);
const ViewersPage = lazy(() =>
  import('./pages/admin/community/ViewersPage').then((m) => ({ default: m.ViewersPage }))
);
const ViewerProfilePage = lazy(() =>
  import('./pages/admin/community/ViewerProfilePage').then((m) => ({ default: m.ViewerProfilePage }))
);
const SubscribersPage = lazy(() =>
  import('./pages/admin/community/SubscribersPage').then((m) => ({ default: m.SubscribersPage }))
);
const ConnectedViewersPage = lazy(() =>
  import('./pages/admin/community/ConnectedViewersPage').then((m) => ({ default: m.ConnectedViewersPage }))
);
const KnownBotsPage = lazy(() =>
  import('./pages/admin/community/KnownBotsPage').then((m) => ({ default: m.KnownBotsPage }))
);
const ManageQuotesPage = lazy(() =>
  import('./pages/admin/community/ManageQuotesPage').then((m) => ({ default: m.ManageQuotesPage }))
);
const AnnouncementsPage = lazy(() =>
  import('./pages/admin/settings/AnnouncementsPage').then((m) => ({ default: m.AnnouncementsPage }))
);
const LoyaltyBonusesPage = lazy(() =>
  import('./pages/admin/settings/LoyaltyBonusesPage').then((m) => ({ default: m.LoyaltyBonusesPage }))
);
const RaidRewardsPage = lazy(() =>
  import('./pages/admin/settings/RaidRewardsPage').then((m) => ({ default: m.RaidRewardsPage }))
);
const PointSettingsPage = lazy(() =>
  import('./pages/admin/settings/points/PointSettingsPage').then((m) => ({ default: m.PointSettingsPage }))
);
const ObsConnectionsPage = lazy(() =>
  import('./pages/admin/operations/ObsConnectionsPage').then((m) => ({ default: m.ObsConnectionsPage }))
);
const FollowerSyncPage = lazy(() =>
  import('./pages/admin/operations/FollowerSyncPage').then((m) => ({ default: m.FollowerSyncPage }))
);
const WebSocketSettingsPage = lazy(() =>
  import('./pages/admin/operations/WebSocketSettingsPage').then((m) => ({ default: m.WebSocketSettingsPage }))
);
const UsageAnalyticsPage = lazy(() =>
  import('./pages/admin/analytics/UsageAnalyticsPage').then((m) => ({ default: m.UsageAnalyticsPage }))
);
const ValidationStatusPage = lazy(() =>
  import('./pages/admin/operations/ValidationStatusPage').then((m) => ({ default: m.ValidationStatusPage }))
);
const BackupsPage = lazy(() =>
  import('./pages/admin/maintenance/BackupsPage').then((m) => ({ default: m.BackupsPage }))
);
const UpdatesLogsPage = lazy(() =>
  import('./pages/admin/maintenance/UpdatesLogsPage').then((m) => ({ default: m.UpdatesLogsPage }))
);
const BotAuthPage = lazy(() =>
  import('./pages/admin/accounts/BotAuthPage').then((m) => ({ default: m.BotAuthPage }))
);
const IntegrationSettingsPage = lazy(() =>
  import('./pages/admin/accounts/IntegrationSettingsPage').then((m) => ({ default: m.IntegrationSettingsPage }))
);
const AppSettingsPage = lazy(() => import('./pages/admin/app/AppSettingsPage').then((m) => ({ default: m.AppSettingsPage })));
const ThemeSettingsPage = lazy(() =>
  import('./pages/admin/themes/ThemeSettingsPage').then((m) => ({ default: m.ThemeSettingsPage }))
);

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      retry: 1,
    },
  },
});

function PageLoader() {
  return (
    <Center py="xl">
      <Loader />
    </Center>
  );
}

function PresenceReporter() {
  const location = useLocation();
  const { status, reportLocation } = useSignalR();

  useEffect(() => {
    if (status === 'connected') {
      reportLocation(`${location.pathname}${location.search}`);
    }
  }, [status, location.pathname, location.search, reportLocation]);

  return null;
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <PtbThemeProvider>
        <SignalRProvider>
          <BrowserRouter>
            <PresenceReporter />
            <PageViewReporter />
            <Suspense fallback={<PageLoader />}>
              <Routes>
                <Route path="/musicplayer" element={<MusicPlayerPage />} />
                <Route element={<AppShellLayout />}>
                  <Route path="/" element={<HomePage />} />
                  <Route path="/commands" element={<CommandsPage />} />
                  <Route path="/acommands" element={<AudioCommandsPage />} />
                  <Route path="/quotes" element={<QuotesPage />} />
                  <Route path="/leaderboards" element={<LeaderboardsPage />} />
                  <Route path="/songrequests" element={<SongRequestsPage />} />
                  <Route path="/giveaway" element={<GiveawayPage />} />
                  <Route path="/play" element={<LiveGamesPage />} />
                  <Route path="/fishing/leaderboard" element={<FishingLeaderboardPage />} />
                  <Route path="/fishing/tournaments" element={<FishingTournamentsPage />} />
                  <Route path="/fishing/help" element={<FishingHelpPage />} />
                  <Route path="/fishing/shop" element={<FishingShopPage />} />
                  <Route path="/fishing/inventory" element={<FishingInventoryPage />} />
                  <Route path="/music" element={<MusicManagerPage />} />
                  <Route path="/playlists" element={<MusicManagerPage />} />
                  <Route path="/bannedsongs" element={<MusicManagerPage />} />
                  <Route path="/songcooldowns" element={<MusicManagerPage />} />
                  <Route path="/viewplaylist/:id" element={<ViewPlaylistPage />} />
                  <Route path="/overlay/editor" element={<OverlayEditorPage />} />
                  <Route path="/overlay/fireworks-queue" element={<FireworksQueuePage />} />
                  <Route path="/overlay/timer" element={<StreamTimerPage />} />
                  <Route path="/overlay/credits" element={<CreditsPage />} />
                  <Route path="/giveaway/draw" element={<GiveawayDrawPage />} />
                  <Route path="/giveaway/settings" element={<GiveawaySettingsPage />} />
                  <Route path="/giveaway/history" element={<GiveawayHistoryPage />} />
                  <Route path="/giveaway/exclusions" element={<GiveawayExclusionsPage />} />
                  <Route path="/wheelspin" element={<WheelSpinPage />} />
                  <Route path="/commands/default" element={<DefaultCommandsPage />} />
                  <Route path="/commands/aliases" element={<AliasesPage />} />
                  <Route path="/commands/external" element={<ExternalCommandsPage />} />
                  <Route path="/actions/commands" element={<ActionCommandsPage />} />
                  <Route path="/actions/keywords" element={<KeywordsPage />} />
                  <Route path="/keywords" element={<KeywordsPage />} />
                  <Route path="/actions/audiocommands" element={<AudioCommandsAdminPage />} />
                  <Route path="/commands/cooldowns" element={<CommandCooldownsPage />} />
                  <Route path="/actions/timers" element={<TimersPage />} />
                  <Route path="/actions/counters" element={<CountersPage />} />
                  <Route path="/actions/globalvariables" element={<GlobalVariablesPage />} />
                  <Route path="/actions/queues" element={<QueuesPage />} />
                  <Route path="/actions/history" element={<ActionHistoryPage />} />
                  <Route path="/actions/manage" element={<ManageActionsPage />} />
                  <Route path="/tools/media" element={<MediaManagerPage />} />
                  <Route path="/games" element={<GamesHubPage />} />
                  <Route path="/games/chat-settings" element={<ChatGameSettingsPage />} />
                  <Route path="/games/raffles" element={<RaffleDefaultsPage />} />
                  <Route path="/games/themes" element={<GameThemesPage />} />
                  <Route path="/games/parachute" element={<ParachuteDropPage />} />
                  <Route path="/games/plinko" element={<PlinkoBouncePage />} />
                  <Route path="/games/balloon" element={<BalloonAscentPage />} />
                  <Route path="/games/curling" element={<CurlingGamePage />} />
                  <Route path="/games/golf" element={<GolfGamePage />} />
                  <Route path="/games/racing" element={<RacingGamePage />} />
                  <Route path="/games/platform" element={<PlatformRoulettePage />} />
                  <Route path="/games/ufoclaw" element={<UfoClawPage />} />
                  <Route path="/games/starship" element={<StarshipExpeditionPage />} />
                  <Route path="/fishing/admin" element={<FishingAdminPage />} />
                  <Route path="/fishing/balance-analysis" element={<FishingBalanceAnalysisPage />} />
                  <Route path="/fishing/imageprocessing" element={<ImageProcessingPage />} />
                  <Route path="/raidhistory" element={<RaidHistoryPage />} />
                  <Route path="/community/auto-shoutouts" element={<AutoShoutoutsPage />} />
                  <Route path="/blacklist" element={<BlacklistPage />} />
                  <Route path="/blacklist/:id" element={<BlacklistPage />} />
                  <Route path="/settings/channel-points" element={<ChannelPointsPage />} />
                  <Route path="/voices" element={<VoicesPage />} />
                  <Route path="/community/viewers" element={<ViewersPage />} />
                  <Route path="/community/viewers/edit" element={<ViewerProfilePage />} />
                  <Route path="/community/subscribers" element={<SubscribersPage />} />
                  <Route path="/community/connected-viewers" element={<ConnectedViewersPage />} />
                  <Route path="/community/known-bots" element={<KnownBotsPage />} />
                  <Route path="/community/quotes" element={<ManageQuotesPage />} />
                  <Route path="/settings/announcements" element={<AnnouncementsPage />} />
                  <Route path="/settings/loyalty-bonuses" element={<LoyaltyBonusesPage />} />
                  <Route path="/settings/raidrewards" element={<RaidRewardsPage />} />
                  <Route path="/settings/points" element={<PointSettingsPage />} />
                  <Route path="/obs/connections" element={<ObsConnectionsPage />} />
                  <Route path="/tools/followers" element={<FollowerSyncPage />} />
                  <Route path="/settings/websockets" element={<WebSocketSettingsPage />} />
                  <Route path="/validation-status" element={<ValidationStatusPage />} />
                  <Route path="/tools/analytics" element={<UsageAnalyticsPage />} />
                  <Route path="/backups" element={<BackupsPage />} />
                  <Route path="/settings/updates" element={<UpdatesLogsPage />} />
                  <Route path="/getting-started" element={<GettingStartedPage />} />
                  <Route path="/settings/bot-auth" element={<BotAuthPage />} />
                  <Route path="/settings/integrations" element={<IntegrationSettingsPage />} />
                  <Route path="/settings/app" element={<AppSettingsPage />} />
                  <Route path="/settings/themes" element={<ThemeSettingsPage />} />
                  <Route path="*" element={<NotFoundPage />} />
                </Route>
              </Routes>
            </Suspense>
          </BrowserRouter>
        </SignalRProvider>
      </PtbThemeProvider>
    </QueryClientProvider>
  );
}
