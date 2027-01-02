using Microsoft.EntityFrameworkCore.Storage;

using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Repository
{
    public interface IUnitOfWork : IDisposable
    {
        IAudioCommandsRepository AudioCommands { get; }
        IDefaultCommandRepository DefaultCommands { get; }
        ISongRequestMetricsRepository SongRequestMetrics { get; }
        ISongRequestHistoryRepository SongRequestHistory { get; }
        IRaidHistoryRepository RaidHistory { get; }
        IViewersRepository Viewers { get; }
        IFollowersRepository Followers { get; }
        IAliasRepository Aliases { get; }
        ISettingsRepository Settings { get; }
        IGlobalVariablesRepository GlobalVariables { get; }
        IGiveawayEntriesRepository GiveawayEntries { get; }
        IGiveawayWinnersRepository GiveawayWinners { get; }
        IGiveawayExclusionRepository GiveawayExclusions { get; }
        ITimerGroupsRepository TimerGroups { get; }
        IDeathCountersRepository DeathCounters { get; }
        IViewerMessageCountsRepository ViewerMessageCounts { get; }
        IViewersTimeRepository ViewersTime { get; }
        IViewerChatHistoriesRepository ViewerChatHistories { get; }
        IViewerNameChangesRepository ViewerNameChanges { get; }
        IActionCommandsRepository ActionCommands { get; }
        IActionKeywordsRepository ActionKeywords { get; }
        IKeywordsRepository Keywords { get; }
        ICountersRepository Counters { get; }
        IQuotesRepository Quotes { get; }
        IAutoShoutoutsRepository AutoShoutouts { get; }
        IWordFiltersRepository WordFilters { get; }
        IKnownBotsRepository KnownBots { get; }
        IPlaylistsRepository Playlists { get; }
        ISubscriptionHistoriesRepository SubscriptionHistories { get; }
        ISongsRepository Songs { get; }
        IBannedSongsRepository BannedSongs { get; }
        ISongCooldownsRepository SongCooldowns { get; }
        ISongRequestViewItemsRepository SongRequestViewItems { get; }
        IExternalCommandsRepository ExternalCommands { get; }
        IBannedViewersRepository BannedViewers { get; }
        IRegisteredVoiceRepository RegisteredVoices { get; }
        IUserRegisteredVoicesRepository UserRegisteredVoices { get; }
        IDiscordTwitchScheduleMapRepository DiscordTwitchEventMap { get; }
        IIpLogRepository IpLogs { get; }
        IWheelRepository Wheels { get; }
        IWheelPropertiesRepository WheelProperties { get; }
        ICooldownsRepository Cooldowns { get; }
        IGameSettingsRepository GameSettings { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipEventRow> StarshipEvents { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipRewardProfileRow> StarshipRewardProfiles { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipExpeditionHistoryRow> StarshipExpeditionHistory { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameScore> GameScores { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.PrizeWinner> PrizeWinners { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameNight> GameNights { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameNightStanding> GameNightStandings { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.ChannelStream> ChannelStreams { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeason> FishingSeasons { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeasonStanding> FishingSeasonStandings { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeasonPlayer> FishingSeasonPlayers { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingGoal> FishingGoals { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingGoalCompletion> FishingGoalCompletions { get; }

        int SaveChanges();
        Task<int> SaveChangesAsync();
        IExecutionStrategy CreateExecutionStrategy();
        Task<IDbContextTransaction> BeginTransactionAsync();
        IPointTypesRepository PointTypes { get; }
        IUserPointsRepository UserPoints { get; }
        IPointCommandsRepository PointCommands { get; }
        IScAiResponsesRepository ScAiResponses { get; }
        IOpenAiResponseCodesRepository OpenAiResponses { get; }

        IActionsRepository Actions { get; }
        ISubActionsRepository SubActions { get; }
        ITriggersRepository Triggers { get; }
        IQueueConfigurationsRepository QueueConfigurations { get; }

        // Fishing repositories
        IFishingRepository FishTypes { get; }
        IFishCatchRepository FishCatches { get; }
        IFishingGoldRepository FishingGolds { get; }
        IFishingShopItemRepository FishingShopItems { get; }
        IUserFishingBoostRepository UserFishingBoosts { get; }
        IUserFishingLoadoutRepository UserFishingLoadouts { get; }
        IFishingSettingsRepository FishingSettings { get; }
        IFishingSnapEventRepository FishingSnapEvents { get; }
        IFishingRepairEventRepository FishingRepairEvents { get; }
        IFishCategoryRepository FishCategories { get; }
        IFishingTournamentRepository FishingTournaments { get; }
        IFishingTournamentFishTypeRepository FishingTournamentFishTypes { get; }
        IFishingTournamentRewardRuleRepository FishingTournamentRewardRules { get; }
        IFishingTournamentCatchRepository FishingTournamentCatches { get; }
        IFishingTournamentEligibleCategoryRepository FishingTournamentEligibleCategories { get; }

        // Overlay repositories
        IOverlayLayoutRepository OverlayLayouts { get; }
        IOverlayWidgetRepository OverlayWidgets { get; }

        // Credits repositories
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditEvent> CreditEvents { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditStreamSession> CreditStreamSessions { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditProfile> CreditProfiles { get; }
        IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditTheme> CreditThemes { get; }

        IOBSConnectionsRepository OBSConnections { get; }
        IUserThemePreferencesRepository UserThemePreferences { get; }
    }
}
