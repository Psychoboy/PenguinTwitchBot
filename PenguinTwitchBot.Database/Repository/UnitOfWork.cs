using PenguinTwitchBot.Database.Repository.Repositories;
using Microsoft.EntityFrameworkCore.Storage;

using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Repository
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly ApplicationDbContext _context;

        public UnitOfWork(ApplicationDbContext context)
        {
            _context = context;
            AudioCommands = new AudioCommandsRepository(_context);
            DefaultCommands = new DefaultCommandRepository(_context);
            SongRequestMetrics = new SongRequestMetricsRepository(_context);
            RaidHistory = new RaidHistoryRepository(_context);
            Viewers = new ViewersRepository(_context);
            Followers = new FollowersRepository(_context);
            Aliases = new AliasRepository(_context);
            Settings = new SettingsRepository(_context);
            GlobalVariables = new GlobalVariablesRepository(_context);
            GiveawayEntries = new GiveawayEntriesRepository(_context);
            GiveawayWinners = new GiveawayWinnersRepository(_context);
            GiveawayExclusions = new GiveawayExclusionRepository(_context);
            TimerGroups = new TimerGroupsRepository(_context);
            DeathCounters = new DeathCountersRepository(_context);
            ViewerMessageCounts = new ViewerMessageCountsRepository(_context);
            ViewersTime = new ViewersTimeRepository(_context);
            ActionCommands = new ActionCommandsRepository(_context);
            ActionKeywords = new ActionKeywordsRepository(_context);
            Keywords = new KeywordsRepository(_context);
            Counters = new CountersRepository(_context);
            Quotes = new QuotesRepository(_context);
            AutoShoutouts = new AutoShoutoutsRepository(_context);
            WordFilters = new WordFiltersRepository(_context);
            KnownBots = new KnowBotsRepository(_context);
            Playlists = new PlaylistsRepository(_context);
            SubscriptionHistories = new SubscriptionHistoriesRepository(_context);
            Songs = new SongsRepository(_context);
            BannedSongs = new BannedSongsRepository(_context);
            SongCooldowns = new SongCooldownsRepository(_context);
            SongRequestViewItems = new SongRequestViewItemsRepository(_context);
            ExternalCommands = new ExternalCommandsRepository(_context);
            BannedViewers = new BannedViewersRepository(_context);
            ViewerChatHistories = new ViewerChatHistoriesRepository(_context);
            ViewerNameChanges = new ViewerNameChangesRepository(_context);
            RegisteredVoices = new RegisteredVoiceRepository(_context);
            UserRegisteredVoices = new UserRegisteredVoicesRepository(_context);
            DiscordTwitchEventMap = new DiscordTwitchScheduleMapRepository(_context);
            SongRequestHistory = new SongRequestHistoryRepository(_context);
            IpLogs = new IpLogRepository(_context);
            Wheels = new WheelRepository(_context);
            WheelProperties = new WheelPropertiesRepository(_context);
            Cooldowns = new CooldownsRepository(_context);
            GameSettings = new GameSettingsRepository(_context);
            StarshipEvents = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipEventRow>(_context);
            StarshipRewardProfiles = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipRewardProfileRow>(_context);
            StarshipExpeditionHistory = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipExpeditionHistoryRow>(_context);
            GameScores = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameScore>(_context);
            PrizeWinners = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.PrizeWinner>(_context);
            GameNights = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameNight>(_context);
            GameNightStandings = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameNightStanding>(_context);
            ChannelStreams = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.ChannelStream>(_context);
            FishingSeasons = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeason>(_context);
            FishingSeasonStandings = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeasonStanding>(_context);
            FishingSeasonPlayers = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeasonPlayer>(_context);
            FishingGoals = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingGoal>(_context);
            FishingGoalCompletions = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingGoalCompletion>(_context);
            PointTypes = new PointTypesRepository(_context);
            UserPoints = new UserPointsRepository(_context);
            PointCommands = new PointCommandsRepository(_context);
            ScAiResponses = new ScAiResponsesRepository(_context);
            OpenAiResponses = new OpenAiResponseCodesRepository(_context);
            Actions = new ActionsRepository(_context);
            SubActions = new SubActionsRepository(_context);
            Triggers = new TriggersRepository(_context);
            QueueConfigurations = new QueueConfigurationsRepository(_context);

            // Initialize fishing repositories
            FishTypes = new FishingRepository(_context);
            FishCatches = new FishCatchRepository(_context);
            FishingGolds = new FishingGoldRepository(_context);
            FishingShopItems = new FishingShopItemRepository(_context);
            UserFishingBoosts = new UserFishingBoostRepository(_context);
            UserFishingLoadouts = new UserFishingLoadoutRepository(_context);
            FishingSettings = new FishingSettingsRepository(_context);
            FishingSnapEvents = new FishingSnapEventRepository(_context);
            FishingRepairEvents = new FishingRepairEventRepository(_context);
            FishCategories = new FishCategoryRepository(_context);
            FishingTournaments = new FishingTournamentRepository(_context);
            FishingTournamentFishTypes = new FishingTournamentFishTypeRepository(_context);
            FishingTournamentRewardRules = new FishingTournamentRewardRuleRepository(_context);
            FishingTournamentCatches = new FishingTournamentCatchRepository(_context);
            FishingTournamentEligibleCategories = new FishingTournamentEligibleCategoryRepository(_context);

            // Initialize overlay repositories
            OverlayLayouts = new OverlayLayoutRepository(_context);
            OverlayWidgets = new OverlayWidgetRepository(_context);

            // Initialize credits repositories
            CreditEvents = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditEvent>(_context);
            CreditStreamSessions = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditStreamSession>(_context);
            CreditProfiles = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditProfile>(_context);
            CreditThemes = new GenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditTheme>(_context);

            OBSConnections = new OBSConnectionsRepository(_context);
            UserThemePreferences = new UserThemePreferencesRepository(_context);
        }

        public IAudioCommandsRepository AudioCommands { get; private set; }
        public IDefaultCommandRepository DefaultCommands { get; private set; }
        public ISongRequestMetricsRepository SongRequestMetrics { get; private set; }
        public ISongRequestHistoryRepository SongRequestHistory { get; private set; }
        public IRaidHistoryRepository RaidHistory { get; private set; }
        public IViewersRepository Viewers { get; private set; }
        public IFollowersRepository Followers { get; private set; }
        public IAliasRepository Aliases { get; private set; }
        public ISettingsRepository Settings { get; private set; }
        public IGlobalVariablesRepository GlobalVariables { get; private set; }
        public IGiveawayEntriesRepository GiveawayEntries { get; private set; }
        public IGiveawayWinnersRepository GiveawayWinners { get; private set; }
        public IGiveawayExclusionRepository GiveawayExclusions { get; private set; }
        public ITimerGroupsRepository TimerGroups { get; private set; }
        public IDeathCountersRepository DeathCounters { get; private set; }
        public IViewerMessageCountsRepository ViewerMessageCounts { get; private set; }
        public IViewersTimeRepository ViewersTime { get; private set; }
        public IViewerChatHistoriesRepository ViewerChatHistories { get; private set; }
        public IViewerNameChangesRepository ViewerNameChanges { get; private set; }
        public IActionCommandsRepository ActionCommands { get; private set; }
        public IActionKeywordsRepository ActionKeywords { get; private set; }
        public IKeywordsRepository Keywords { get; private set; }
        public ICountersRepository Counters { get; private set; }
        public IQuotesRepository Quotes { get; private set; }
        public IAutoShoutoutsRepository AutoShoutouts { get; private set; }
        public IWordFiltersRepository WordFilters { get; private set; }
        public IKnownBotsRepository KnownBots { get; private set; }
        public IPlaylistsRepository Playlists { get; private set; }
        public ISubscriptionHistoriesRepository SubscriptionHistories { get; private set; }
        public ISongsRepository Songs { get; private set; }
        public IBannedSongsRepository BannedSongs { get; private set; }
        public ISongCooldownsRepository SongCooldowns { get; private set; }
        public ISongRequestViewItemsRepository SongRequestViewItems { get; private set; }
        public IExternalCommandsRepository ExternalCommands { get; private set; }
        public IBannedViewersRepository BannedViewers { get; private set; }
        public IRegisteredVoiceRepository RegisteredVoices { get; private set; }
        public IUserRegisteredVoicesRepository UserRegisteredVoices { get; private set; }
        public IDiscordTwitchScheduleMapRepository DiscordTwitchEventMap { get; private set; }
        public IIpLogRepository IpLogs { get; private set; }
        public IWheelRepository Wheels { get; private set; }
        public IWheelPropertiesRepository WheelProperties { get; private set; }
        public ICooldownsRepository Cooldowns { get; private set; }
        public IGameSettingsRepository GameSettings { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipEventRow> StarshipEvents { get; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipRewardProfileRow> StarshipRewardProfiles { get; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.StarshipExpeditionHistoryRow> StarshipExpeditionHistory { get; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameScore> GameScores { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.PrizeWinner> PrizeWinners { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameNight> GameNights { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Games.GameNightStanding> GameNightStandings { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.ChannelStream> ChannelStreams { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeason> FishingSeasons { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeasonStanding> FishingSeasonStandings { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingSeasonPlayer> FishingSeasonPlayers { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingGoal> FishingGoals { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Fishing.FishingGoalCompletion> FishingGoalCompletions { get; private set; }
        public IPointTypesRepository PointTypes { get; private set; }
        public IUserPointsRepository UserPoints { get; private set; }
        public IPointCommandsRepository PointCommands { get; private set; }
        public IScAiResponsesRepository ScAiResponses { get; private set; }
        public IOpenAiResponseCodesRepository OpenAiResponses { get; private set; }
        public IActionsRepository Actions { get; private set; }
        public ISubActionsRepository SubActions { get; private set; }
        public ITriggersRepository Triggers { get; private set; }
        public IQueueConfigurationsRepository QueueConfigurations { get; private set; }

        // Fishing repository properties
        public IFishingRepository FishTypes { get; private set; }
        public IFishCatchRepository FishCatches { get; private set; }
        public IFishingGoldRepository FishingGolds { get; private set; }
        public IFishingShopItemRepository FishingShopItems { get; private set; }
        public IUserFishingBoostRepository UserFishingBoosts { get; private set; }
        public IUserFishingLoadoutRepository UserFishingLoadouts { get; private set; }
        public IFishingSettingsRepository FishingSettings { get; private set; }
        public IFishingSnapEventRepository FishingSnapEvents { get; private set; }
        public IFishingRepairEventRepository FishingRepairEvents { get; private set; }
        public IFishCategoryRepository FishCategories { get; private set; }
        public IFishingTournamentRepository FishingTournaments { get; private set; }
        public IFishingTournamentFishTypeRepository FishingTournamentFishTypes { get; private set; }
        public IFishingTournamentRewardRuleRepository FishingTournamentRewardRules { get; private set; }
        public IFishingTournamentCatchRepository FishingTournamentCatches { get; private set; }
        public IFishingTournamentEligibleCategoryRepository FishingTournamentEligibleCategories { get; private set; }

        // Overlay repository properties
        public IOverlayLayoutRepository OverlayLayouts { get; private set; }
        public IOverlayWidgetRepository OverlayWidgets { get; private set; }

        // Credits repository properties
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditEvent> CreditEvents { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditStreamSession> CreditStreamSessions { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditProfile> CreditProfiles { get; private set; }
        public IGenericRepository<PenguinTwitchBot.Database.Bot.Models.Credits.CreditTheme> CreditThemes { get; private set; }

        public IOBSConnectionsRepository OBSConnections { get; private set; }
        public IUserThemePreferencesRepository UserThemePreferences { get; private set; }

        public void Dispose()
        {
            _context.Dispose();
            GC.SuppressFinalize(this);
        }

        public int SaveChanges()
        {
            return _context.SaveChanges();
        }

        public Task<int> SaveChangesAsync()
        {
            return _context.SaveChangesAsync();
        }

        public IExecutionStrategy CreateExecutionStrategy()
        {
            return _context.Database.CreateExecutionStrategy();
        }

        public Task<IDbContextTransaction> BeginTransactionAsync()
        {
            return _context.Database.BeginTransactionAsync();
        }
    }
}
