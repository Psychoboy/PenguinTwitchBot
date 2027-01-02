using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Giveaway;
using PenguinTwitchBot.Database.Bot.Models.IpLogs;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using PenguinTwitchBot.Database.Bot.Models.Wheel;
using PenguinTwitchBot.Database.Bot.Models.Obs;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Credits;
using PenguinTwitchBot.Database.Bot.Models.Themes;
using PenguinTwitchBot.Database.Bot.Core;
using PenguinTwitchBot.Database.Bot.DatabaseTools;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Core.Database
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
    {
        public DbSet<GiveawayEntry> GiveawayEntries { get; set; } = null!;
        public DbSet<GiveawayWinner> GiveawayWinners { get; set; } = null!;
        public DbSet<GiveawayExclusion> GiveawayExclusions { get; set; } = null!;
        public DbSet<Viewer> Viewers { get; set; } = null!;
        public DbSet<Follower> Followers { get; set; } = null!;
        public DbSet<Counter> Counters { get; set; } = null!;
        public DbSet<ActionCommand> ActionCommands { get; set; } = null!;
        public DbSet<ActionKeyword> ActionKeywords { get; set; } = null!;
        public DbSet<AudioCommand> AudioCommands { get; set; } = null!;
        public DbSet<ViewerTime> ViewersTime { get; set; } = null!;
        public DbSet<ViewerMessageCount> ViewerMessageCounts { get; set; } = null!;
        public DbSet<ViewerChatHistory> ViewerChatHistories { get; set; } = null!;
        public DbSet<ViewerNameChange> ViewerNameChanges { get; set; } = null!;
        public DbSet<DeathCounter> DeathCounters { get; set; } = null!;
        public DbSet<KeywordType> Keywords { get; set; } = null!;
        public DbSet<Setting> Settings { get; set; } = null!;
        public DbSet<GlobalVariable> GlobalVariables { get; set; } = null!;
        public DbSet<MusicPlaylist> Playlists { get; set; } = null!;
        public DbSet<Song> Songs { get; set; } = null!;
        public DbSet<SongRequestViewItem> SongRequestViewItems { get; set; } = null!;
        public DbSet<QuoteType> Quotes { get; set; } = null!;
        public DbSet<RaidHistoryEntry> RaidHistory { get; set; } = null!;
        public DbSet<AutoShoutout> AutoShoutouts { get; set; } = null!;
        public DbSet<TimerGroup> TimerGroups { get; set; } = null!;
        public DbSet<WordFilter> WordFilters { get; set; } = null!;
        public DbSet<SubscriptionHistory> SubscriptionHistories { get; set; } = null!;
        public DbSet<AliasModel> Aliases { get; set; } = null!;
        public DbSet<KnownBot> KnownBots { get; set; } = null!;
        public DbSet<DefaultCommand> DefaultCommands { get; set; } = null!;
        public DbSet<Models.Metrics.SongRequestMetric> SongRequestMetrics { get; set; } = null!;
        public DbSet<Models.Metrics.SongRequestHistory> SongRequestHistories { get; set; } = null!;
        public DbSet<ExternalCommands> ExternalCommands { get; set; } = null!;
        public DbSet<BannedViewer> BannedViewers { get; set; } = null!;
        public DbSet<RegisteredVoice> RegisteredVoices { get; set; } = null!;
        public DbSet<UserRegisteredVoice> UserRegisteredVoices { get; set; } = null!;
        public DbSet<DiscordEventMap> DiscordEvents { get; set; }
        public DbSet<IpLogEntry> IpLogEntrys { get; set; }
        public DbSet<Wheel> Wheels { get; set; }
        public DbSet<WheelProperty> WheelProperties { get; set; }
        public DbSet<CurrentCooldowns> Cooldowns { get; set; }
        public DbSet<Models.Games.GameSetting> GameSettings { get; set; }
        public DbSet<Models.Games.StarshipEventRow> StarshipEvents { get; set; } = null!;
        public DbSet<Models.Games.StarshipRewardProfileRow> StarshipRewardProfiles { get; set; } = null!;
        public DbSet<Models.Games.StarshipExpeditionHistoryRow> StarshipExpeditionHistory { get; set; } = null!;
        public DbSet<Models.Games.GameScore> GameScores { get; set; } = null!;
        public DbSet<Models.Games.PrizeWinner> PrizeWinners { get; set; } = null!;
        public DbSet<Models.Games.GameNight> GameNights { get; set; } = null!;
        public DbSet<Models.Games.GameNightStanding> GameNightStandings { get; set; } = null!;
        public DbSet<Models.ChannelStream> ChannelStreams { get; set; } = null!;
        public DbSet<Models.Fishing.FishingSeason> FishingSeasons { get; set; } = null!;
        public DbSet<Models.Fishing.FishingSeasonStanding> FishingSeasonStandings { get; set; } = null!;
        public DbSet<Models.Fishing.FishingSeasonPlayer> FishingSeasonPlayers { get; set; } = null!;
        public DbSet<Models.Fishing.FishingGoal> FishingGoals { get; set; } = null!;
        public DbSet<Models.Fishing.FishingGoalCompletion> FishingGoalCompletions { get; set; } = null!;
        public DbSet<Models.Points.PointType> PointTypes { get; set; }
        public DbSet<Models.Points.UserPoints> UserPoints { get; set; }
        public DbSet<Models.Points.PointCommand> PointCommands { get; set; }

        public DbSet<Models.ScAiResponseCodes> ScAiResponseCodes { get; set; }
        public DbSet<Models.OpenAiResponseCode> OpenAiResponseCodes { get; set; } = null!;

        // Fishing tables
        public DbSet<FishType> FishTypes { get; set; } = null!;
        public DbSet<FishCategory> FishCategories { get; set; } = null!;
        public DbSet<FishCatch> FishCatches { get; set; } = null!;
        public DbSet<FishingSnapEvent> FishingSnapEvents { get; set; } = null!;
        public DbSet<FishingRepairEvent> FishingRepairEvents { get; set; } = null!;
        public DbSet<Models.Analytics.UsageDailyCount> UsageDailyCounts { get; set; } = null!;
        public DbSet<Models.Analytics.UsageEmoteImage> UsageEmoteImages { get; set; } = null!;
        public DbSet<FishingGold> FishingGolds { get; set; } = null!;
        public DbSet<FishingShopItem> FishingShopItems { get; set; } = null!;
        public DbSet<UserFishingBoost> UserFishingBoosts { get; set; } = null!;
        public DbSet<UserFishingLoadout> UserFishingLoadouts { get; set; } = null!;
        public DbSet<FishingSettings> FishingSettings { get; set; } = null!;
        public DbSet<FishingTournament> FishingTournaments { get; set; } = null!;
        public DbSet<FishingTournamentFishType> FishingTournamentFishTypes { get; set; } = null!;
        public DbSet<FishingTournamentEligibleCategory> FishingTournamentEligibleCategories { get; set; } = null!;
        public DbSet<FishingTournamentRewardRule> FishingTournamentRewardRules { get; set; } = null!;
        public DbSet<FishingTournamentCatch> FishingTournamentCatches { get; set; } = null!;

        public DbSet<ActionType> Actions { get; set; } = null!;
        public DbSet<SubActionType> SubActions { get; set; } = null!;
        public DbSet<Models.Actions.Triggers.TriggerType> Triggers { get; set; } = null!;
        public DbSet<Models.Queues.QueueConfiguration> QueueConfigurations { get; set; } = null!;
        public DbSet<OBSConnection> OBSConnections { get; set; } = null!;

        // Overlay tables
        public DbSet<OverlayLayout> OverlayLayouts { get; set; } = null!;
        public DbSet<OverlayWidget> OverlayWidgets { get; set; } = null!;

        // Credits tables
        public DbSet<CreditEvent> CreditEvents { get; set; } = null!;
        public DbSet<CreditStreamSession> CreditStreamSessions { get; set; } = null!;
        public DbSet<CreditProfile> CreditProfiles { get; set; } = null!;
        public DbSet<CreditTheme> CreditThemes { get; set; } = null!;

        public DbSet<BannedSong> BannedSongs { get; set; } = null!;
        public DbSet<SongCooldown> SongCooldowns { get; set; } = null!;
        public DbSet<UserThemePreference> UserThemePreferences { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Configure DateTime properties for database provider compatibility
            var provider = Database.IsNpgsql() ? "postgres" : Database.IsSqlite() ? "sqlite" : null;
            modelBuilder.ConfigureDateTimes(provider);
            modelBuilder.Entity<Models.Games.StarshipEventRow>().Property(row => row.DocumentJson)
                .HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
            modelBuilder.Entity<Models.Games.StarshipRewardProfileRow>().Property(row => row.DocumentJson)
                .HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
            modelBuilder.Entity<Models.Games.StarshipExpeditionHistoryRow>().Property(row => row.SnapshotJson)
                .HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");

            modelBuilder.Entity<SongRequestViewItem>()
            .HasKey(c => c.Id);

            modelBuilder.Entity<SongRequestViewItem>()
            .Property(c => c.Id)
            .ValueGeneratedNever();

            modelBuilder.Entity<MusicPlaylist>().Navigation(t => t.Songs).AutoInclude();
            modelBuilder.Entity<Wheel>().Navigation(t => t.Properties).AutoInclude();

            modelBuilder.Entity<Wheel>()
                .HasMany(t => t.Properties)
                .WithOne(t => t.Wheel)
                .HasForeignKey(t => t.WheelId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MusicPlaylist>()
                .HasMany(t => t.Songs)
                .WithOne(t => t.MusicPlaylist)
                .HasForeignKey(t => t.MusicPlaylistId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure TPC (Table Per Concrete Type) for SubActions
            modelBuilder.ConfigureSubActions();

            // Configure the relationship between ActionType and TriggerType (one-to-many)
            modelBuilder.Entity<ActionType>()
                .HasMany(a => a.Triggers)
                .WithOne(t => t.Action)
                .HasForeignKey(t => t.ActionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Models.Queues.QueueConfiguration>()
                .HasIndex(q => q.Name)
                .IsUnique();

            modelBuilder.Entity<BannedSong>()
                .HasIndex(b => b.SongId)
                .IsUnique();

            modelBuilder.Entity<Viewer>()
                .HasIndex(v => v.UserId)
                .IsUnique();

            modelBuilder.Entity<Viewer>()
                .ToTable(t => t.HasCheckConstraint("CK_Viewers_UserId_NotEmpty", "\"UserId\" <> ''"));

            modelBuilder.Entity<Viewer>()
                .Property(v => v.Username)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<ViewerNameChange>()
                .Property(c => c.OldUsername)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<ViewerNameChange>()
                .Property(c => c.NewUsername)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<Follower>()
                .HasIndex(f => f.UserId)
                .IsUnique();

            modelBuilder.Entity<Follower>()
                .ToTable(t => t.HasCheckConstraint("CK_Followers_UserId_NotEmpty", "\"UserId\" <> ''"));

            modelBuilder.Entity<Follower>()
                .Property(f => f.Username)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<Follower>()
                .Property(f => f.FollowEventDispatched)
                .HasDefaultValue(true);

            // AutoShoutout name normalization at model level
            modelBuilder.Entity<AutoShoutout>()
                .Property(a => a.Name)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            // Alias name is a chat command identifier — always looked up as lowercase
            modelBuilder.Entity<AliasModel>()
                .Property(a => a.AliasName)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            // Voices: separate independent tables
            modelBuilder.Entity<RegisteredVoice>().ToTable("RegisteredVoices");
            modelBuilder.Entity<UserRegisteredVoice>().ToTable("UserRegisteredVoices");

            // TTS registered voice usernames — admin may enter mixed-case but lookup uses Twitch login (lowercase)
            modelBuilder.Entity<UserRegisteredVoice>()
                .Property(u => u.Username)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<Models.Games.GameSetting>()
                .Property(g => g.GameName)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<Models.Games.GameSetting>()
                .Property(g => g.SettingName)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<GlobalVariable>()
                .Property(variable => variable.Name)
                .HasMaxLength(255)
                .HasConversion(
                    value => GlobalVariable.NormalizeName(value),
                    value => GlobalVariable.NormalizeName(value));

            // Configure FishCatch with proper column constraints and index
            modelBuilder.Entity<FishCatch>()
                .Property(e => e.UserId)
                .HasMaxLength(255)
                .IsRequired();

            modelBuilder.Entity<FishCatch>()
                .HasIndex(e => new { e.UserId, e.CaughtAt })
                .HasDatabaseName("IX_FishCatches_UserId_CaughtAt");

            // Covers per-user, per-fish lookups (personal best/catch count/dex) that the UserId+CaughtAt index doesn't serve well.
            modelBuilder.Entity<FishCatch>()
                .HasIndex(e => new { e.UserId, e.FishTypeId })
                .HasDatabaseName("IX_FishCatches_UserId_FishTypeId");

            // Speeds up the global "most valuable catches" and "recent catches" leaderboard queries (ORDER BY ... DESC LIMIT n with no WHERE clause).
            modelBuilder.Entity<FishCatch>()
                .HasIndex(e => e.GoldEarned)
                .HasDatabaseName("IX_FishCatches_GoldEarned");

            modelBuilder.Entity<FishCatch>()
                .HasIndex(e => e.CaughtAt)
                .HasDatabaseName("IX_FishCatches_CaughtAt");

            // UserId has no relational FK here (external user id), so EF won't auto-index it like it does for ShopItemId.
            // Both columns are filtered on nearly every fishing action (catch, purchase, equip/unequip).
            modelBuilder.Entity<UserFishingBoost>()
                .HasIndex(e => new { e.UserId, e.IsEquipped })
                .HasDatabaseName("IX_UserFishingBoosts_UserId_IsEquipped");

            modelBuilder.Entity<UserFishingLoadout>()
                .HasIndex(e => e.UserId)
                .HasDatabaseName("IX_UserFishingLoadouts_UserId");

            // FishingGolds is looked up by UserId on nearly every catch/purchase and previously had no index at all (full table scan).
            modelBuilder.Entity<FishingGold>()
                .HasIndex(e => e.UserId)
                .HasDatabaseName("IX_FishingGolds_UserId");

            modelBuilder.Entity<FishingSnapEvent>()
                .Property(e => e.UserId)
                .HasMaxLength(255)
                .IsRequired();

            modelBuilder.Entity<FishingSnapEvent>()
                .Property(e => e.SnapType)
                .HasMaxLength(16)
                .IsRequired();

            modelBuilder.Entity<FishingSnapEvent>()
                .Property(e => e.TotalGoldLost)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<FishingSnapEvent>()
                .HasIndex(e => new { e.UserId, e.SnappedAt })
                .HasDatabaseName("IX_FishingSnapEvents_UserId_SnappedAt");

            modelBuilder.Entity<FishingSnapEvent>()
                .HasIndex(e => new { e.SnapType, e.SnappedAt })
                .HasDatabaseName("IX_FishingSnapEvents_SnapType_SnappedAt");

            modelBuilder.Entity<Models.Analytics.UsageDailyCount>()
                .HasIndex(e => new { e.Day, e.Category, e.Item, e.UserId })
                .IsUnique();

            modelBuilder.Entity<Models.Analytics.UsageDailyCount>()
                .HasIndex(e => new { e.Category, e.Day });

            modelBuilder.Entity<FishingRepairEvent>()
                .Property(e => e.UserId)
                .HasMaxLength(255)
                .IsRequired();

            modelBuilder.Entity<FishingRepairEvent>()
                .Property(e => e.GoldPaid)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<FishingRepairEvent>()
                .HasIndex(e => new { e.UserId, e.RepairedAt })
                .HasDatabaseName("IX_FishingRepairEvents_UserId_RepairedAt");

            modelBuilder.Entity<FishingRepairEvent>()
                .HasIndex(e => new { e.EquipmentSlot, e.RepairedAt })
                .HasDatabaseName("IX_FishingRepairEvents_EquipmentSlot_RepairedAt");

            modelBuilder.Entity<FishingRepairEvent>()
                .HasIndex(e => e.RepairedAt)
                .HasDatabaseName("IX_FishingRepairEvents_RepairedAt");

            modelBuilder.Entity<FishingTournament>()
                .HasMany(t => t.EligibleFish)
                .WithOne(e => e.FishingTournament)
                .HasForeignKey(e => e.FishingTournamentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FishingTournament>()
                .HasMany(t => t.EligibleCategories)
                .WithOne(c => c.FishingTournament)
                .HasForeignKey(c => c.FishingTournamentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FishingTournament>()
                .HasMany(t => t.RewardRules)
                .WithOne(r => r.FishingTournament)
                .HasForeignKey(r => r.FishingTournamentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FishingTournament>()
                .HasIndex(t => new { t.Enabled, t.Status, t.StartsAtUtc })
                .HasDatabaseName("IX_FishingTournaments_Enabled_Status_StartsAtUtc");

            modelBuilder.Entity<FishingTournament>()
                .HasOne(t => t.EntryFeePointType)
                .WithMany()
                .HasForeignKey(t => t.EntryFeePointTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishType>()
                .HasIndex(e => e.PersonUserId)
                .HasDatabaseName("IX_FishTypes_PersonUserId");

            modelBuilder.Entity<FishingTournamentFishType>()
                .HasIndex(e => new { e.FishingTournamentId, e.FishTypeId })
                .IsUnique()
                .HasDatabaseName("IX_FishingTournamentFishTypes_Tournament_Fish");

            modelBuilder.Entity<FishingTournamentFishType>()
                .HasOne(e => e.FishType)
                .WithMany()
                .HasForeignKey(e => e.FishTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingTournamentRewardRule>()
                .HasIndex(e => new { e.FishingTournamentId, e.ScoreCategory, e.TargetFishTypeId, e.Placement, e.PointTypeId })
                .IsUnique()
                .HasDatabaseName("IX_FishingTournamentRewardRules_Tournament_Category_Placement_PointType");

            modelBuilder.Entity<FishingTournamentRewardRule>()
                .HasIndex(e => new { e.FishingTournamentId, e.ScoreCategory, e.Placement, e.PointTypeId })
                .IsUnique()
                .HasDatabaseName("IX_FishingTournamentRewardRules_Tournament_Category_Placement_General_PointType")
                .HasFilter("\"TargetFishTypeId\" IS NULL");

            modelBuilder.Entity<FishingTournamentRewardRule>()
                .HasOne(r => r.PointType)
                .WithMany()
                .HasForeignKey(r => r.PointTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingTournamentRewardRule>()
                .HasOne(r => r.TargetFishType)
                .WithMany()
                .HasForeignKey(r => r.TargetFishTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingTournamentCatch>()
                .HasIndex(e => new { e.FishingTournamentId, e.FishCatchId })
                .IsUnique()
                .HasDatabaseName("IX_FishingTournamentCatches_Tournament_Catch");

            modelBuilder.Entity<FishingTournamentCatch>()
                .HasIndex(e => new { e.FishingTournamentId, e.UserId })
                .HasDatabaseName("IX_FishingTournamentCatches_Tournament_User");

            modelBuilder.Entity<FishingTournamentCatch>()
                .HasOne(e => e.FishingTournament)
                .WithMany()
                .HasForeignKey(e => e.FishingTournamentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Keep the tournament snapshot when the source catch is purged by a user data reset.
            modelBuilder.Entity<FishingTournamentCatch>()
                .HasOne(e => e.FishCatch)
                .WithMany()
                .HasForeignKey(e => e.FishCatchId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Models.Metrics.SongRequestHistory>()
                .HasIndex(e => new { e.SongId, e.RequestDate })
                .HasDatabaseName("IX_SongRequestHistories_SongId_RequestDate");

            modelBuilder.Entity<Models.Metrics.SongRequestHistory>()
                .HasIndex(e => new { e.RequestDate, e.SongId })
                .HasDatabaseName("IX_SongRequestHistories_RequestDate_SongId");

            // Hot-path trigger lookups (events, commands, keywords, timers, default commands)
            modelBuilder.Entity<Models.Actions.Triggers.TriggerType>()
                .HasIndex(t => new { t.Type, t.Enabled, t.CommandId })
                .HasDatabaseName("IX_Triggers_Type_Enabled_CommandId")
                .HasFilter("\"CommandId\" IS NOT NULL");

            modelBuilder.Entity<Models.Actions.Triggers.TriggerType>()
                .HasIndex(t => new { t.Type, t.Enabled, t.KeywordId })
                .HasDatabaseName("IX_Triggers_Type_Enabled_KeywordId")
                .HasFilter("\"KeywordId\" IS NOT NULL");

            modelBuilder.Entity<Models.Actions.Triggers.TriggerType>()
                .HasIndex(t => new { t.Type, t.Enabled, t.Name })
                .HasDatabaseName("IX_Triggers_Type_Enabled_Name");

            modelBuilder.Entity<Models.Actions.Triggers.TriggerType>()
                .HasIndex(t => new { t.Type, t.TimerGroupId })
                .HasDatabaseName("IX_Triggers_Type_TimerGroupId")
                .HasFilter("\"TimerGroupId\" IS NOT NULL");

            modelBuilder.Entity<Models.Actions.Triggers.TriggerType>()
                .HasIndex(t => new { t.Type, t.DefaultCommandId })
                .HasDatabaseName("IX_Triggers_Type_DefaultCommandId")
                .HasFilter("\"DefaultCommandId\" IS NOT NULL");

            // High-growth IP log queries (duplicate IP lookup, retention cleanup, username fallback)
            modelBuilder.Entity<IpLogEntry>()
                .HasIndex(e => e.Ip)
                .HasDatabaseName("IX_IpLogEntrys_Ip");

            modelBuilder.Entity<IpLogEntry>()
                .HasIndex(e => e.ConnectedDate)
                .HasDatabaseName("IX_IpLogEntrys_ConnectedDate");

            modelBuilder.Entity<IpLogEntry>()
                .HasIndex(e => e.Username)
                .HasDatabaseName("IX_IpLogEntrys_Username");

            // Composite descending leaderboard & rank indexes
            modelBuilder.Entity<ViewerMessageCount>()
                .HasIndex(e => new { e.banned, e.MessageCount })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ViewerMessageCounts_banned_MessageCount");

            modelBuilder.Entity<ViewerTime>()
                .HasIndex(e => new { e.banned, e.Time })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ViewersTime_banned_Time");

            // Periodic raid tracker polling & raider lookups
            modelBuilder.Entity<RaidHistoryEntry>()
                .HasIndex(e => e.LastCheckOnline)
                .HasDatabaseName("IX_RaidHistory_LastCheckOnline");

            modelBuilder.Entity<RaidHistoryEntry>()
                .HasIndex(e => e.UserId)
                .HasDatabaseName("IX_RaidHistory_UserId");

            // Default paginated follower listing sort order
            modelBuilder.Entity<Follower>()
                .HasIndex(e => new { e.FollowDate, e.Username })
                .IsDescending(true, false)
                .HasDatabaseName("IX_Followers_FollowDate_Username");

            // SubscriptionHistory normalization and query indexes
            modelBuilder.Entity<SubscriptionHistory>()
                .Property(s => s.Username)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<SubscriptionHistory>()
                .Property(s => s.DisplayName)
                .HasMaxLength(255)
                .HasDefaultValue(string.Empty);

            modelBuilder.Entity<SubscriptionHistory>()
                .Property(s => s.Tier)
                .HasMaxLength(16)
                .HasDefaultValue(string.Empty);

            modelBuilder.Entity<SubscriptionHistory>()
                .Property(s => s.GifterName)
                .HasMaxLength(255);

            modelBuilder.Entity<SubscriptionHistory>()
                .HasIndex(s => s.UserId)
                .HasDatabaseName("IX_SubscriptionHistories_UserId");

            modelBuilder.Entity<SubscriptionHistory>()
                .HasIndex(s => new { s.IsActive, s.TotalMonths, s.Username })
                .IsDescending(false, true, false)
                .HasDatabaseName("IX_SubscriptionHistories_IsActive_TotalMonths");

            modelBuilder.Entity<SubscriptionHistory>()
                .HasIndex(s => new { s.IsActive, s.ConsecutiveMonths, s.Username })
                .IsDescending(false, true, false)
                .HasDatabaseName("IX_SubscriptionHistories_IsActive_ConsecutiveMonths");

            // Partial indexes for periodic subscriber/editor sync on Viewers
            modelBuilder.Entity<Viewer>()
                .HasIndex(v => v.isSub)
                .HasDatabaseName("IX_Viewers_isSub")
                .HasFilter(Database.IsNpgsql() ? "\"isSub\" = true" : "\"isSub\" = 1");

            modelBuilder.Entity<Viewer>()
                .HasIndex(v => v.isEditor)
                .HasDatabaseName("IX_Viewers_isEditor")
                .HasFilter(Database.IsNpgsql() ? "\"isEditor\" = true" : "\"isEditor\" = 1");

            // Medium-priority lookup indexes
            modelBuilder.Entity<AliasModel>()
                .HasIndex(a => a.AliasName)
                .HasDatabaseName("IX_Aliases_AliasName");

            modelBuilder.Entity<UserRegisteredVoice>()
                .HasIndex(u => u.UserId)
                .HasDatabaseName("IX_UserRegisteredVoices_UserId");

            modelBuilder.Entity<Song>()
                .HasIndex(s => s.SongId)
                .HasDatabaseName("IX_Songs_SongId");

            modelBuilder.Entity<SongCooldown>()
                .HasIndex(c => c.CooldownExpiresAt)
                .HasDatabaseName("IX_SongCooldowns_CooldownExpiresAt");

            modelBuilder.Entity<TimerGroup>()
                .HasIndex(t => new { t.Active, t.NextRun })
                .HasDatabaseName("IX_TimerGroups_Active_NextRun");

            modelBuilder.Entity<ActionType>()
                .HasIndex(a => a.Name)
                .HasDatabaseName("IX_Actions_Name");

            modelBuilder.Entity<DefaultCommand>()
                .HasIndex(c => c.ModuleName)
                .HasDatabaseName("IX_DefaultCommands_ModuleName");

            modelBuilder.Entity<DiscordEventMap>()
                .HasIndex(d => d.TwitchEventId)
                .HasDatabaseName("IX_DiscordEvents_TwitchEventId");

            modelBuilder.Entity<DiscordEventMap>()
                .HasIndex(d => d.DiscordEventId)
                .HasDatabaseName("IX_DiscordEvents_DiscordEventId");

            modelBuilder.Entity<OverlayLayout>()
                .HasMany(l => l.Widgets)
                .WithOne(w => w.Layout)
                .HasForeignKey(w => w.OverlayLayoutId)
                .OnDelete(DeleteBehavior.Cascade);

            // Credits tables configuration
            var jsonColumnType = Database.IsNpgsql() ? "jsonb" : "TEXT";

            modelBuilder.Entity<CreditEvent>()
                .Property(e => e.MetadataJson)
                .HasColumnType(jsonColumnType);

            modelBuilder.Entity<CreditEvent>()
                .Property(e => e.Username)
                .HasMaxLength(255)
                .HasConversion(
                    v => UsernameNormalizer.Normalize(v),
                    v => UsernameNormalizer.Normalize(v));

            modelBuilder.Entity<CreditEvent>()
                .HasOne(e => e.StreamSession)
                .WithMany()
                .HasForeignKey(e => e.StreamSessionId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<CreditProfile>()
                .Property(p => p.ConfigJson)
                .HasColumnType(jsonColumnType);

            modelBuilder.Entity<CreditProfile>()
                .HasOne(p => p.Theme)
                .WithMany()
                .HasForeignKey(p => p.ThemeId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<CreditTheme>()
                .Property(t => t.ThemeJson)
                .HasColumnType(jsonColumnType);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var primaryKey = entityType.FindPrimaryKey();
                if (primaryKey is { Properties.Count: 1 } && primaryKey.Properties[0].ClrType == typeof(Guid))
                {
                    primaryKey.Properties[0].ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd;
                    primaryKey.Properties[0].SetValueGeneratorFactory((_, _) => new UuidV7ValueGenerator());
                }
            }
        }
    }
}