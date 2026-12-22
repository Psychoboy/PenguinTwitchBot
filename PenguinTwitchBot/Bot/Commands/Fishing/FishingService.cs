using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Helpers;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    /// <summary>
    /// Core fishing service for fish types, catches, gold, and settings management.
    /// Use specialized services for shop, inventory, gameplay, analytics, and leaderboards.
    /// </summary>
    public class FishingService : IFishingService
    {
        private const string FishingTournamentStartTriggerName = "FishingTournament.Start";
        private const string FishingTournamentEndTriggerName = "FishingTournament.End";

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FishingService> _logger;
        private readonly IPointsSystem _pointsSystem;
        private readonly IWebSocketMessenger? _webSocketMessenger;
        private readonly IFishingAudioResolver? _audioResolver;
        private readonly IFishingOverlayDisplaySettingsService? _overlayDisplaySettingsService;
        private readonly IDisplayNameResolver? _displayNameResolver;

        private readonly Lock _cacheLock = new();
        private List<FishType>? _cachedFishTypes;
        private FishingSettings? _cachedSettings;
        private readonly IPeopleFishStore? _peopleFishStore;
        private readonly SemaphoreSlim _settingsInitLock = new(1, 1);
        private long _fishTypesCacheGeneration;
        private long _settingsCacheGeneration;

        public FishingService(
            IServiceScopeFactory scopeFactory,
            ILogger<FishingService> logger,
            IPointsSystem pointsSystem,
            IWebSocketMessenger? webSocketMessenger = null,
            IFishingAudioResolver? audioResolver = null,
            IFishingOverlayDisplaySettingsService? overlayDisplaySettingsService = null,
            IDisplayNameResolver? displayNameResolver = null,
            IPeopleFishStore? peopleFishStore = null)
        {
            _peopleFishStore = peopleFishStore;
            _displayNameResolver = displayNameResolver;
            _scopeFactory = scopeFactory;
            _logger = logger;
            _pointsSystem = pointsSystem;
            _webSocketMessenger = webSocketMessenger;
            _audioResolver = audioResolver;
            _overlayDisplaySettingsService = overlayDisplaySettingsService;
        }

        public void InvalidateCache()
        {
            lock (_cacheLock)
            {
                _cachedFishTypes = null;
                _cachedSettings = null;
                _fishTypesCacheGeneration++;
                _settingsCacheGeneration++;
            }
        }

        #region Fish Type Management

        public async Task<List<FishType>> GetAllFishTypes()
        {
            long generation;
            lock (_cacheLock)
            {
                if (_cachedFishTypes != null)
                {
                    return _cachedFishTypes;
                }
                generation = _fishTypesCacheGeneration;
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var list = await db.FishTypes.GetAsync(orderBy: q => q.OrderBy(f => f.Name), includeProperties: "Categories");

            lock (_cacheLock)
            {
                if (_fishTypesCacheGeneration == generation)
                {
                    _cachedFishTypes = list;
                }
            }
            return list;
        }

        public async Task<List<FishType>> GetFishTypesWithCatches()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var catchQuery = db.FishCatches.Query();
            return await db.FishTypes
                .Find(f => f.Enabled && catchQuery.Any(c => c.FishTypeId == f.Id))
                .OrderBy(f => f.Name)
                .ToListAsync();
        }

        public async Task<FishType?> GetFishTypeById(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            // Callers save this back through UpdateFishType, which replaces the categories, so they must be loaded.
            return await db.FishTypes.Find(f => f.Id == id).Include(f => f.Categories).FirstOrDefaultAsync();
        }

        public async Task AddFishType(FishType fishType)
        {
            FishingValueRules.NormalizeAndValidate(fishType);
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.FishTypes.Add(fishType);
            await db.SaveChangesAsync();
            InvalidateCache();
        }

        public async Task UpdateFishType(FishType fishType)
        {
            FishingValueRules.NormalizeAndValidate(fishType);
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var existing = await db.FishTypes
                .Find(f => f.Id == fishType.Id)
                .Include(f => f.Categories)
                .FirstOrDefaultAsync();

            if (existing == null)
            {
                db.FishTypes.Add(fishType);
                await db.SaveChangesAsync();
                InvalidateCache();
                return;
            }

            existing.Name = fishType.Name;
            existing.Rarity = fishType.Rarity;
            existing.BaseWeight = fishType.BaseWeight;
            existing.BaseGold = fishType.BaseGold;
            existing.ImageFileName = fishType.ImageFileName;
            // The People Fish sync decides whether a people fish is on; an editor's earlier copy mustn't undo that.
            if (existing.PersonUserId == null) existing.Enabled = fishType.Enabled;
            existing.PersonOverrides = fishType.PersonOverrides;

            db.FishCategories.RemoveRange(existing.Categories);
            existing.Categories = fishType.Categories
                .Select(category => new FishCategory { Category = category.Category })
                .ToList();

            await db.SaveChangesAsync();
            InvalidateCache();
        }

        public async Task DeleteFishType(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var fishType = await db.FishTypes.GetByIdAsync(id);
            if (fishType != null && fishType.PersonUserId == null)
            {
                db.FishTypes.Remove(fishType);
                await db.SaveChangesAsync();
                InvalidateCache();
            }
        }

        #endregion

        #region Fish Catch Queries

        public async Task<List<FishCatch>> GetTopCatchesForFishType(Guid fishTypeId, int count = 10)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishCatches
                .Find(c => c.FishTypeId == fishTypeId)
                .Include(c => c.FishType)
                .OrderByDescending(c => c.Stars)
                .ThenByDescending(c => c.Weight)
                .Take(count)
                .ToListAsync();
        }

        public async Task<FishCatch?> GetUserBestCatchForFishType(string userId, Guid fishTypeId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishCatches
                .Find(c => c.UserId == userId && c.FishTypeId == fishTypeId)
                .Include(c => c.FishType)
                .OrderByDescending(c => c.Stars)
                .ThenByDescending(c => c.Weight)
                .FirstOrDefaultAsync();
        }

        public async Task<int> GetUserCatchCountForFishType(string userId, Guid fishTypeId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishCatches
                .Find(c => c.UserId == userId && c.FishTypeId == fishTypeId)
                .CountAsync();
        }

        public async Task<Dictionary<Guid, FishCatch>> GetUserBestCatchesForAllFishTypes(string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var bestCatches = await db.FishCatches
                .Find(c => c.UserId == userId)
                .Include(c => c.FishType)
                .GroupBy(c => c.FishTypeId)
                .Select(g => g.OrderByDescending(c => c.Stars)
                             .ThenByDescending(c => c.Weight)
                             .ThenByDescending(c => c.CaughtAt)
                             .FirstOrDefault())
                .OfType<FishCatch>()
                .ToListAsync();

            return bestCatches.ToDictionary(c => c.FishTypeId, c => c);
        }

        public async Task<Dictionary<Guid, int>> GetUserCatchCountsForAllFishTypes(string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var counts = await db.FishCatches
                .Find(c => c.UserId == userId)
                .GroupBy(c => c.FishTypeId)
                .Select(g => new { FishTypeId = g.Key, Count = g.Count() })
                .ToListAsync();

            return counts.ToDictionary(c => c.FishTypeId, c => c.Count);
        }

        public async Task<List<FishingTournament>> GetAllFishingTournaments(int count = 100)
        {
            count = Math.Max(1, Math.Min(count, 500));

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            return await db.FishingTournaments.Query()
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                        .ThenInclude(f => f.Categories)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .OrderByDescending(t => t.StartsAtUtc)
                .Take(count)
                .ToListAsync();
        }

        public async Task<List<FishingTournament>> GetCurrentFishingTournaments()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            return await db.FishingTournaments.Query()
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                        .ThenInclude(f => f.Categories)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .Where(t => t.Enabled && (t.Status == FishingTournamentStatus.Active || t.Status == FishingTournamentStatus.Scheduled))
                .OrderBy(t => t.Status)
                .ThenBy(t => t.StartsAtUtc)
                .ToListAsync();
        }

        public async Task<List<FishingTournament>> GetPastFishingTournaments(int count = 25)
        {
            count = Math.Max(1, Math.Min(count, 100));

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            return await db.FishingTournaments.Query()
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                        .ThenInclude(f => f.Categories)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .Where(t => t.Status == FishingTournamentStatus.Completed || t.Status == FishingTournamentStatus.Cancelled)
                .OrderByDescending(t => t.EndsAtUtc ?? t.StartsAtUtc)
                .Take(count)
                .ToListAsync();
        }

        public async Task<List<FishCatch>> GetRecentCatches(int count = 20)
        {
            count = Math.Max(1, Math.Min(count, 100));

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            return await context.FishCatches
                .Include(c => c.FishType)
                .OrderByDescending(c => c.CaughtAt)
                .Take(count)
                .ToListAsync();
        }

        public async Task<FishingTournament?> GetFishingTournamentById(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            return await db.FishingTournaments
                .Find(t => t.Id == id)
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                        .ThenInclude(f => f.Categories)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .FirstOrDefaultAsync();
        }

        public async Task<List<FishingTournamentStanding>> GetFishingTournamentStandings(Guid tournamentId, int count = 10)
        {
            count = Math.Max(1, Math.Min(count, 100));

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var tournament = await db.FishingTournaments
                .Find(t => t.Id == tournamentId)
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                        .ThenInclude(f => f.Categories)
                .Include(t => t.EligibleCategories)
                .FirstOrDefaultAsync();

            if (tournament == null)
            {
                return [];
            }

            var catches = await GetTournamentCatches(db, tournament, null, useLinkedCatchesOnly: true);
            if (catches.Count == 0)
            {
                return [];
            }

            var targetFishTypeId = tournament.PrimaryScoreCategory == FishingTournamentScoreCategory.SpecificFish && tournament.EligibleFish.Count == 1
                ? (Guid?)tournament.EligibleFish.First().FishTypeId
                : null;

            var standings = CalculateStandings(catches, tournament.PrimaryScoreCategory, targetFishTypeId)
                .Take(count)
                .Select((standing, index) => new FishingTournamentStanding
                {
                    Rank = index + 1,
                    UserId = standing.UserId,
                    Username = standing.Username,
                    Score = standing.Score,
                    CatchCount = standing.CatchCount,
                    LastCaughtAtUtc = standing.LastCaughtAtUtc
                })
                .ToList();
            await ApplyDisplayNamesAsync(standings);
            return standings;
        }

        public async Task<Dictionary<Guid, FishingTournamentRewardStanding>> GetFishingTournamentRewardStandings(Guid tournamentId)
        {
            var results = new Dictionary<Guid, FishingTournamentRewardStanding>();

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var tournament = await db.FishingTournaments
                .Find(t => t.Id == tournamentId)
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                        .ThenInclude(f => f.Categories)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                .FirstOrDefaultAsync();

            if (tournament == null || tournament.RewardRules.Count == 0)
            {
                return results;
            }

            // Mirrors settlement: a completed tournament has EndsAtUtc set, so the window matches what was awarded.
            var catches = await GetTournamentCatches(db, tournament, null, useLinkedCatchesOnly: false);
            if (catches.Count == 0)
            {
                return results;
            }

            foreach (var rewardRule in tournament.RewardRules.Where(rule => rule.Enabled))
            {
                var winner = CalculateStandings(catches, rewardRule)
                    .Take(rewardRule.Placement)
                    .LastOrDefault();

                if (winner == null)
                {
                    continue;
                }

                results[rewardRule.Id] = new FishingTournamentRewardStanding
                {
                    RewardRuleId = rewardRule.Id,
                    UserId = winner.UserId,
                    Username = winner.Username,
                    Score = winner.Score,
                    CatchCount = winner.CatchCount
                };
            }

            var names = await ResolveDisplayNamesAsync(results.Values.Select(r => r.UserId));
            foreach (var standing in results.Values) standing.DisplayName = names.Get(standing.UserId, standing.Username);
            return results;
        }

        public async Task<FishingTournament?> StartFishingTournament(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var tournament = await db.FishingTournaments
                .Find(t => t.Id == id)
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleCategories)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .FirstOrDefaultAsync();

            if (tournament == null)
            {
                return null;
            }

            if (tournament.Status is FishingTournamentStatus.Completed or FishingTournamentStatus.Cancelled)
            {
                return tournament;
            }

            var now = DateTime.UtcNow;
            var wasActive = tournament.Status == FishingTournamentStatus.Active;
            tournament.Enabled = true;
            tournament.Status = FishingTournamentStatus.Active;
            tournament.StartsAtUtc = now;
            tournament.EndsAtUtc = now.AddMinutes(Math.Max(1, tournament.RunDurationMinutes));

            await db.SaveChangesAsync();

            if (!wasActive)
            {
                await TriggerFishingTournamentLifecycleActionsAsync(tournament, TriggerTypes.FishingTournamentStart, FishingTournamentStartTriggerName);
            }

            return tournament;
        }

        public Task<FishingTournament?> CloneAndStartFishingTournament(Guid templateTournamentId) =>
            CloneAndStartFishingTournament(templateTournamentId, null);

        public async Task<FishingTournament?> CloneAndStartFishingTournament(Guid templateTournamentId, int? durationOverrideMinutes)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var template = await db.FishingTournaments
                .Find(t => t.Id == templateTournamentId)
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EligibleFish)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                .FirstOrDefaultAsync();

            if (template == null)
            {
                return null;
            }

            var duration = durationOverrideMinutes.HasValue && durationOverrideMinutes.Value > 0
                ? durationOverrideMinutes.Value
                : Math.Max(1, template.RunDurationMinutes);

            var clonedTournament = new FishingTournament
            {
                Name = string.IsNullOrWhiteSpace(template.Name)
                    ? $"Tournament {DateTime.UtcNow:yyyy-MM-dd HH:mm}"
                    : $"{template.Name} ({DateTime.UtcNow:yyyy-MM-dd HH:mm})",
                Description = template.Description,
                Enabled = true,
                Status = FishingTournamentStatus.Scheduled,
                PrimaryScoreCategory = template.PrimaryScoreCategory,
                StartsAtUtc = null,
                EndsAtUtc = null,
                AutoScheduleEnabled = false,
                AutoScheduleCron = string.Empty,
                RunDurationMinutes = duration,
                EntryFeeAmount = template.EntryFeeAmount,
                EntryFeePointTypeId = template.EntryFeePointTypeId,
                EligibleFish = template.EligibleFish
                    .Select(fish => new FishingTournamentFishType { FishTypeId = fish.FishTypeId })
                    .ToList(),
                EligibleCategories = template.EligibleCategories
                    .Select(category => new FishingTournamentEligibleCategory { Category = category.Category })
                    .ToList(),
                RewardRules = template.RewardRules
                    .Select(rule => new FishingTournamentRewardRule
                    {
                        ScoreCategory = rule.ScoreCategory,
                        TargetFishTypeId = rule.TargetFishTypeId,
                        RewardKind = rule.RewardKind,
                        Placement = rule.Placement,
                        Points = rule.Points,
                        EntryFeePercentage = rule.EntryFeePercentage,
                        PointTypeId = rule.PointTypeId,
                        GoldAmount = rule.GoldAmount,
                        Enabled = rule.Enabled
                    })
                    .ToList()
            };

            db.FishingTournaments.Add(clonedTournament);
            await db.SaveChangesAsync();

            return await StartFishingTournament(clonedTournament.Id);
        }

        public async Task<FishingTournament?> ReopenFishingTournament(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var tournament = await db.FishingTournaments
                .Find(t => t.Id == id)
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleCategories)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .FirstOrDefaultAsync();

            if (tournament == null)
            {
                return null;
            }

            if (tournament.Status is not (FishingTournamentStatus.Completed or FishingTournamentStatus.Cancelled))
            {
                return tournament;
            }

            var linkedCatches = await db.FishingTournamentCatches.GetAsync(link => link.FishingTournamentId == id);

            if (linkedCatches.Count > 0)
            {
                db.FishingTournamentCatches.RemoveRange(linkedCatches);
            }

            tournament.Enabled = true;
            tournament.Status = FishingTournamentStatus.Scheduled;
            tournament.StartsAtUtc = null;
            tournament.EndsAtUtc = null;

            await db.SaveChangesAsync();
            return tournament;
        }

        public async Task<FishingTournament> SaveFishingTournament(FishingTournament tournament)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var persistedTournament = await db.FishingTournaments
                .Find(t => t.Id == tournament.Id)
                .AsSplitQuery()
                .Include(t => t.EligibleFish)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                .FirstOrDefaultAsync();

            if (persistedTournament == null)
            {
                db.FishingTournaments.Add(tournament);
                await db.SaveChangesAsync();
                return tournament;
            }

            persistedTournament.Name = tournament.Name;
            persistedTournament.Description = tournament.Description;
            persistedTournament.Enabled = tournament.Enabled;
            persistedTournament.Status = tournament.Status;
            persistedTournament.PrimaryScoreCategory = tournament.PrimaryScoreCategory;
            persistedTournament.StartsAtUtc = tournament.StartsAtUtc;
            persistedTournament.EndsAtUtc = tournament.EndsAtUtc;
            persistedTournament.AutoScheduleEnabled = tournament.AutoScheduleEnabled;
            persistedTournament.AutoScheduleCron = tournament.AutoScheduleCron;
            persistedTournament.RunDurationMinutes = tournament.RunDurationMinutes;
            persistedTournament.EntryFeeAmount = tournament.EntryFeeAmount;
            persistedTournament.EntryFeePointTypeId = tournament.EntryFeePointTypeId;

            db.FishingTournamentFishTypes.RemoveRange(persistedTournament.EligibleFish);
            db.FishingTournamentRewardRules.RemoveRange(persistedTournament.RewardRules);
            db.FishingTournamentEligibleCategories.RemoveRange(persistedTournament.EligibleCategories);

            persistedTournament.EligibleFish = tournament.EligibleFish
                .Select(fish => new FishingTournamentFishType
                {
                    FishTypeId = fish.FishTypeId
                })
                .ToList();

            persistedTournament.EligibleCategories = tournament.EligibleCategories
                .Select(category => new FishingTournamentEligibleCategory
                {
                    Category = category.Category
                })
                .ToList();

            persistedTournament.RewardRules = tournament.RewardRules
                .Select(rule => new FishingTournamentRewardRule
                {
                    ScoreCategory = rule.ScoreCategory,
                    TargetFishTypeId = rule.TargetFishTypeId,
                    RewardKind = rule.RewardKind,
                    Placement = rule.Placement,
                    Points = rule.Points,
                    EntryFeePercentage = rule.EntryFeePercentage,
                    PointTypeId = rule.PointTypeId,
                    GoldAmount = rule.GoldAmount,
                    Enabled = rule.Enabled
                })
                .ToList();

            await db.SaveChangesAsync();
            return persistedTournament;
        }

        public async Task<FishingTournament?> EndFishingTournament(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var tournament = await db.FishingTournaments
                .Find(t => t.Id == id)
                .AsSplitQuery()
                .Include(t => t.EntryFeePointType)
                .Include(t => t.EligibleFish)
                    .ThenInclude(e => e.FishType)
                .Include(t => t.EligibleCategories)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.PointType)
                .Include(t => t.RewardRules)
                    .ThenInclude(r => r.TargetFishType)
                .FirstOrDefaultAsync();

            if (tournament == null)
            {
                return null;
            }

            // Only settle once: skip if already Completed or Cancelled.
            if (tournament.Status is FishingTournamentStatus.Completed or FishingTournamentStatus.Cancelled)
            {
                return tournament;
            }

            // Gold credits and the completion flip share this db/SaveChangesAsync so a failed save can't leave gold
            // credited against a tournament that a retry would settle again.
            var settlementEndUtc = DateTime.UtcNow;
            var settlementCatches = await GetTournamentCatches(db, tournament, settlementEndUtc, useLinkedCatchesOnly: false);
            var rewardWinners = await SettleFishingTournamentRewards(db, tournament, settlementCatches);

            tournament.Status = FishingTournamentStatus.Completed;
            tournament.Enabled = false;
            tournament.EndsAtUtc = settlementEndUtc;

            await db.SaveChangesAsync();

            var podiumStandings = CalculateStandings(settlementCatches, tournament.PrimaryScoreCategory)
                .Take(3)
                .Select((standing, index) => new FishingTournamentStanding
                {
                    Rank = index + 1,
                    UserId = standing.UserId,
                    Username = standing.Username,
                    Score = standing.Score,
                    CatchCount = standing.CatchCount,
                    LastCaughtAtUtc = standing.LastCaughtAtUtc
                })
                .ToList();
            await ApplyDisplayNamesAsync(podiumStandings);

            await TriggerFishingTournamentLifecycleActionsAsync(
                tournament,
                TriggerTypes.FishingTournamentEnd,
                FishingTournamentEndTriggerName,
                rewardWinners,
                podiumStandings);

            await BroadcastTournamentEndedAsync(tournament, rewardWinners, podiumStandings);

            var frenzyService = scope.ServiceProvider.GetService<IFishingFrenzyService>();
            if (frenzyService != null)
            {
                await frenzyService.StopFrenzyForTournamentAsync(tournament.Id, announceInChat: false);
            }

            return tournament;
        }

        public async Task<FishingTournament> StartQuickTournamentAsync(QuickTournamentRequest request)
        {
            var duration = Math.Clamp(request.DurationMinutes, 1, 240);
            var rawTheme = (request.Theme ?? "Random").Trim();

            var allFish = await GetAllFishTypes();
            var enabledFish = allFish.Where(f => f.Enabled).ToList();
            var categoryStats = enabledFish
                .SelectMany(f => f.Categories
                    .Select(c => c.Category?.Trim())
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .Select(c => (Category: c!, Fish: f)))
                .GroupBy(x => x.Category, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => (Total: g.Count(), Accessible: g.Count(x => x.Fish.Rarity <= FishRarity.Rare)),
                    StringComparer.OrdinalIgnoreCase);

            var dbCategories = categoryStats.Keys
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var randomScorePool = new[]
            {
                FishingTournamentScoreCategory.Largest,
                FishingTournamentScoreCategory.Smallest,
                FishingTournamentScoreCategory.MostValuable,
                FishingTournamentScoreCategory.MostCatches,
                FishingTournamentScoreCategory.TotalWeight
            };

            static string FormatScoreLabel(FishingTournamentScoreCategory cat) => FishingFormatHelper.FormatScoreCategory(cat);
            var eventTypeLabel = duration <= 15 ? "Blitz" : duration <= 45 ? "Derby" : "Tournament";
            var durationTag = duration >= 60 && duration % 60 == 0
                ? $"{duration / 60}h"
                : duration > 60
                    ? $"{duration / 60}h {duration % 60}m"
                    : $"{duration}m";

            string titlePrefix;
            FishingTournamentScoreCategory scoreCategory;
            string? eligibleCategory = null;

            if (request.ThemeIsCategory)
            {
                // A category may be named like a launcher mode (e.g. "All").
                var matchedCategory = dbCategories.FirstOrDefault(c => c.Equals(rawTheme, StringComparison.OrdinalIgnoreCase)) ?? rawTheme;
                eligibleCategory = matchedCategory;
                scoreCategory = request.ScoreCategoryOverride
                    ?? randomScorePool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(randomScorePool.Length)];
                titlePrefix = $"{matchedCategory} {FormatScoreLabel(scoreCategory)} {eventTypeLabel}";
            }
            else if (rawTheme.Equals("Random", StringComparison.OrdinalIgnoreCase))
            {
                // Pick randomly between "All Fish" and categories with at least 5 enabled fish
                // AND at least 2 accessible (Common/Uncommon/Rare) fish so ultra-rare categories
                // like Mythical-only aren't picked for short blitzes.
                var randomEligibleCategories = categoryStats
                    .Where(kvp => kvp.Value.Total >= 5 && kvp.Value.Accessible >= 2)
                    .Select(kvp => kvp.Key)
                    .ToList();
                if (randomEligibleCategories.Count == 0)
                {
                    randomEligibleCategories = categoryStats
                        .Where(kvp => kvp.Value.Accessible >= 1)
                        .Select(kvp => kvp.Key)
                        .ToList();
                }

                var pool = new List<string?> { null };
                pool.AddRange(randomEligibleCategories);
                eligibleCategory = pool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(pool.Count)];
                scoreCategory = request.ScoreCategoryOverride
                    ?? randomScorePool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(randomScorePool.Length)];
                titlePrefix = string.IsNullOrWhiteSpace(eligibleCategory)
                    ? $"All Fish {FormatScoreLabel(scoreCategory)} {eventTypeLabel}"
                    : $"{eligibleCategory} {FormatScoreLabel(scoreCategory)} {eventTypeLabel}";
            }
            else if (rawTheme.Equals("AllFish", StringComparison.OrdinalIgnoreCase) || rawTheme.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                scoreCategory = request.ScoreCategoryOverride
                    ?? randomScorePool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(randomScorePool.Length)];
                titlePrefix = $"All Fish {FormatScoreLabel(scoreCategory)} {eventTypeLabel}";
            }
            else if (dbCategories.FirstOrDefault(c => c.Equals(rawTheme, StringComparison.OrdinalIgnoreCase)) is string matchedDbCategory)
            {
                eligibleCategory = matchedDbCategory;
                scoreCategory = request.ScoreCategoryOverride
                    ?? randomScorePool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(randomScorePool.Length)];
                titlePrefix = $"{matchedDbCategory} {FormatScoreLabel(scoreCategory)} {eventTypeLabel}";
            }
            else if (rawTheme.Equals("Smallest", StringComparison.OrdinalIgnoreCase))
            {
                scoreCategory = request.ScoreCategoryOverride ?? FishingTournamentScoreCategory.Smallest;
                titlePrefix = $"Smallest Catch {eventTypeLabel}";
            }
            else if (rawTheme.Equals("MostValuable", StringComparison.OrdinalIgnoreCase) || rawTheme.Equals("MostGold", StringComparison.OrdinalIgnoreCase))
            {
                scoreCategory = request.ScoreCategoryOverride ?? FishingTournamentScoreCategory.MostValuable;
                titlePrefix = $"Gold Rush {eventTypeLabel}";
            }
            else if (rawTheme.Equals("MostCatches", StringComparison.OrdinalIgnoreCase))
            {
                scoreCategory = request.ScoreCategoryOverride ?? FishingTournamentScoreCategory.MostCatches;
                titlePrefix = $"Most Catches {eventTypeLabel}";
            }
            else if (rawTheme.Equals("TotalWeight", StringComparison.OrdinalIgnoreCase))
            {
                scoreCategory = request.ScoreCategoryOverride ?? FishingTournamentScoreCategory.TotalWeight;
                titlePrefix = $"Heavy Haul {eventTypeLabel}";
            }
            else
            {
                // Treat any other value as a dynamic fish category name
                eligibleCategory = rawTheme;
                scoreCategory = request.ScoreCategoryOverride
                    ?? randomScorePool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(randomScorePool.Length)];
                titlePrefix = $"{rawTheme} {FormatScoreLabel(scoreCategory)} {eventTypeLabel}";
            }

            var settings = await GetSettings();
            var rewardEntries = request.RewardOverrides
                ?? FishingCatchRewardCalculator.ParseQuickTournamentRewards(settings?.QuickTournamentRewardsJson);

            var rewardRules = rewardEntries
                .Where(e => e != null && e.Placement >= 1 && e.Placement <= 10 && e.PointTypeId != Guid.Empty && (e.Points > 0 || (e.GoldAmount ?? 0) > 0))
                .GroupBy(e => (e.Placement, e.PointTypeId))
                .Select(g =>
                {
                    var first = g.First();
                    return new FishingTournamentRewardRule
                    {
                        ScoreCategory = scoreCategory,
                        RewardKind = FishingTournamentRewardKind.Points,
                        Placement = first.Placement,
                        PointTypeId = first.PointTypeId,
                        Points = Math.Max(0, first.Points),
                        GoldAmount = first.GoldAmount > 0 ? first.GoldAmount : null,
                        Enabled = true
                    };
                })
                .ToList();

            var tournament = new FishingTournament
            {
                Name = !string.IsNullOrWhiteSpace(request.CustomName)
                    ? request.CustomName.Trim()
                    : $"{titlePrefix} ({durationTag})",
                Description = $"Quick downtime blitz tournament ({duration} minutes).",
                Enabled = true,
                Status = FishingTournamentStatus.Scheduled,
                PrimaryScoreCategory = scoreCategory,
                RunDurationMinutes = duration,
                EligibleCategories = string.IsNullOrWhiteSpace(eligibleCategory)
                    ? []
                    : [new FishingTournamentEligibleCategory { Category = eligibleCategory }],
                RewardRules = rewardRules
            };

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.FishingTournaments.Add(tournament);
            await db.SaveChangesAsync();

            var started = await StartFishingTournament(tournament.Id);
            if (started == null || started.Status != FishingTournamentStatus.Active)
            {
                throw new InvalidOperationException("Failed to activate quick tournament.");
            }
            await BroadcastTournamentUpdateAsync();
            return started;
        }

        public async Task<UserFishingDexSummary> GetUserDexSummaryAsync(string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var enabledFish = (await GetAllFishTypes()).Where(f => f.Enabled).ToList();
            var enabledFishIds = enabledFish.Where(f => f.PersonUserId == null).Select(f => f.Id).ToHashSet();
            var totalEnabledSpecies = enabledFishIds.Count;

            var userCatches = db.FishCatches.Find(c => c.UserId == userId);
            var totalCatches = await userCatches.CountAsync();
            var caughtSpeciesIds = (await userCatches.Select(c => c.FishTypeId).Distinct().ToListAsync()).ToHashSet();
            var caughtSpeciesCount = caughtSpeciesIds.Count(id => enabledFishIds.Contains(id));

            var bestCatch = await userCatches
                .Include(c => c.FishType)
                .OrderByDescending(c => c.GoldEarned)
                .ThenByDescending(c => c.Weight)
                .FirstOrDefaultAsync();

            var gold = await db.FishingGolds.Find(g => g.UserId == userId).FirstOrDefaultAsync();

            return new UserFishingDexSummary
            {
                CaughtSpeciesCount = caughtSpeciesCount,
                TotalSpeciesCount = totalEnabledSpecies,
                TotalCatches = totalCatches,
                TotalGold = gold?.TotalGold ?? 0,
                BestCatchFishName = bestCatch?.FishType?.Name,
                BestCatchWeight = bestCatch?.Weight ?? 0,
                BestCatchStars = bestCatch?.Stars ?? 0,
                BestCatchGold = bestCatch?.GoldEarned ?? 0,
                PeopleGroups = FishingDexGroup.ForPeople(enabledFish, caughtSpeciesIds)
            };
        }

        private async Task BroadcastTournamentUpdateAsync()
        {
            if (_webSocketMessenger == null) return;
            try
            {
                await _webSocketMessenger.AddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(new { tournamentUpdate = true }));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to broadcast tournament update via WebSocket");
            }
        }

        private async Task BroadcastTournamentEndedAsync(
            FishingTournament tournament,
            List<TournamentRewardWinner> rewardWinners,
            List<FishingTournamentStanding> standings)
        {
            if (_webSocketMessenger == null) return;
            try
            {
                var settings = await GetSettings();
                if (_overlayDisplaySettingsService != null && _overlayDisplaySettingsService.GetCached() == null)
                {
                    await _overlayDisplaySettingsService.GetAsync();
                }

                var (soundEnabled, soundUrl, soundVolume) = _audioResolver is FishingAudioResolver concreteAudioResolver
                    ? concreteAudioResolver.ResolveFrenzyAudio(settings)
                    : (
                        settings?.SoundEnabled ?? true,
                        _audioResolver != null
                            ? _audioResolver.ResolveFrenzySoundUrl(settings)
                            : (string.IsNullOrWhiteSpace(settings?.FrenzySoundPath)
                                ? FishingAudioResolver.DefaultFrenzySoundUrl
                                : settings.FrenzySoundPath),
                        Math.Clamp(settings?.SoundVolume ?? 0.8, 0.0, 1.0));

                var podium = standings.Select(s =>
                {
                    var matchingRewards = rewardWinners
                        .Where(w => w.UserId == s.UserId && w.Placement == s.Rank)
                        .ToList();

                    var rewardParts = new List<string>();
                    foreach (var r in matchingRewards)
                    {
                        if (r.RewardAmount > 0)
                        {
                            var ptName = string.IsNullOrWhiteSpace(r.PointTypeName) ? "pts" : r.PointTypeName;
                            rewardParts.Add($"+{FishingFormatHelper.FormatCompactNumber(r.RewardAmount)} {ptName}");
                        }
                        if (r.GoldAmount > 0)
                        {
                            rewardParts.Add($"+{FishingFormatHelper.FormatCompactNumber(r.GoldAmount)}g");
                        }
                    }

                    return new
                    {
                        rank = s.Rank,
                        username = s.DisplayName,
                        score = s.Score,
                        catchCount = s.CatchCount,
                        rewards = rewardParts
                    };
                }).ToList();

                var payload = new
                {
                    tournamentEnded = new
                    {
                        id = tournament.Id,
                        name = tournament.Name,
                        scoreCategory = tournament.PrimaryScoreCategory.ToString(),
                        podium,
                        soundEnabled,
                        soundVolume,
                        soundUrl
                    }
                };

                await _webSocketMessenger.AddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(payload));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to broadcast tournament ended podium via WebSocket");
            }
        }

        private async Task<List<TournamentRewardWinner>> SettleFishingTournamentRewards(
            IUnitOfWork db,
            FishingTournament tournament,
            List<TournamentCatchEntry> catches)
        {
            var winners = new List<TournamentRewardWinner>();

            if (tournament.RewardRules.Count == 0 || catches.Count == 0)
            {
                return winners;
            }

            foreach (var rewardRule in tournament.RewardRules.Where(rule => rule.Enabled).OrderBy(rule => rule.Placement))
            {
                var standings = CalculateStandings(catches, rewardRule)
                    .Take(rewardRule.Placement)
                    .ToList();

                var winner = standings.Count == rewardRule.Placement ? standings[^1] : null;
                if (winner == null)
                {
                    continue;
                }

                var rewardAmount = rewardRule.RewardKind == FishingTournamentRewardKind.EntryFeePercentage
                    ? Math.Max(0L, (long)Math.Round((tournament.EntryFeeAmount ?? 0L) * ((rewardRule.EntryFeePercentage ?? 0) / 100.0), MidpointRounding.AwayFromZero))
                    : Math.Max(0L, rewardRule.Points);

                var goldAmount = Math.Max(0L, rewardRule.GoldAmount ?? 0L);

                if (rewardAmount <= 0 && goldAmount <= 0)
                {
                    continue;
                }

                if (rewardAmount > 0)
                {
                    await _pointsSystem.AddPointsByUserId(winner.UserId, rewardRule.PointTypeId, rewardAmount);
                }

                if (goldAmount > 0)
                {
                    var gold = await db.FishingGolds.Find(g => g.UserId == winner.UserId).FirstOrDefaultAsync();
                    var existingTotal = gold?.TotalGold ?? 0;

                    // TotalGold is a 32-bit column; clamp the sum (not just the reward) so the persisted
                    // balance and the reported/logged amount never diverge or silently wrap.
                    var clampedTotal = Math.Clamp(existingTotal + goldAmount, 0L, int.MaxValue);
                    goldAmount = clampedTotal - existingTotal;

                    if (gold == null)
                    {
                        db.FishingGolds.Add(new FishingGold { UserId = winner.UserId, Username = winner.Username, TotalGold = (int)clampedTotal });
                    }
                    else
                    {
                        gold.TotalGold = (int)clampedTotal;
                        gold.Username = winner.Username;
                    }
                }

                winners.Add(new TournamentRewardWinner
                {
                    UserId = winner.UserId,
                    Username = winner.Username,
                    Placement = rewardRule.Placement,
                    PointTypeId = rewardRule.PointTypeId,
                    PointTypeName = rewardRule.PointType?.Name ?? string.Empty,
                    ScoreCategory = rewardRule.ScoreCategory,
                    RewardKind = rewardRule.RewardKind,
                    RewardAmount = rewardAmount,
                    GoldAmount = goldAmount
                });

                _logger.LogInformation(
                    "Settled tournament {TournamentId} reward for {Username}: placement {Placement}, category {Category}, amount {Amount} on point type {PointTypeId}, gold {Gold}",
                    tournament.Id,
                    winner.Username,
                    rewardRule.Placement,
                    rewardRule.ScoreCategory,
                    rewardAmount,
                    rewardRule.PointTypeId,
                    goldAmount);
            }

            return winners;
        }

        private async Task TriggerFishingTournamentLifecycleActionsAsync(
            FishingTournament tournament,
            TriggerTypes triggerType,
            string triggerName,
            List<TournamentRewardWinner>? rewardWinners = null,
            List<FishingTournamentStanding>? podiumStandings = null)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();
                var messageSettingsService = scope.ServiceProvider.GetService<IFishingMessageSettingsService>();

                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(triggerType, triggerName);
                if (actions.Count == 0)
                {
                    return;
                }

                var eligibleFishNames = tournament.EligibleFish
                    .Select(item => item.FishType?.Name)
                    .OfType<string>()
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var rewardWinnerList = rewardWinners ?? [];
                var podiumList = podiumStandings ?? [];
                var names = await ResolveDisplayNamesAsync(rewardWinnerList.Select(w => w.UserId).Concat(podiumList.Select(p => p.UserId)));
                foreach (var winner in rewardWinnerList) winner.DisplayName = names.Get(winner.UserId, winner.Username);
                foreach (var standing in podiumList) standing.DisplayName = names.Get(standing.UserId, standing.Username);
                var messageSettings = messageSettingsService != null
                    ? await messageSettingsService.GetAsync()
                    : new FishingMessageSettings();

                foreach (var action in actions)
                {
                    var hasMatchingEnabledTrigger = action.Triggers.Any(trigger =>
                        trigger.Type == triggerType &&
                        trigger.Enabled &&
                        string.Equals(trigger.Name, triggerName, StringComparison.Ordinal));

                    if (!hasMatchingEnabledTrigger)
                    {
                        continue;
                    }

                    var variables = new ConcurrentDictionary<string, string>();
                    PopulateTournamentLifecycleVariables(variables, tournament, eligibleFishNames, rewardWinnerList, podiumList, messageSettings);

                    await actionService.EnqueueAction(variables, action);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error triggering fishing tournament lifecycle action for trigger {TriggerName}", triggerName);
            }
        }

        private async Task<IReadOnlyDictionary<string, string>> ResolveDisplayNamesAsync(IEnumerable<string> userIds) =>
            _displayNameResolver == null ? new Dictionary<string, string>() : await _displayNameResolver.ByUserIdsAsync(userIds);

        private async Task ApplyDisplayNamesAsync(List<FishingTournamentStanding> standings)
        {
            var names = await ResolveDisplayNamesAsync(standings.Select(s => s.UserId));
            foreach (var standing in standings) standing.DisplayName = names.Get(standing.UserId, standing.Username);
        }

        internal static void PopulateTournamentLifecycleVariables(
            ConcurrentDictionary<string, string> variables,
            FishingTournament tournament,
            List<string> eligibleFishNames,
            List<TournamentRewardWinner> rewardWinners,
            List<FishingTournamentStanding>? podiumStandings = null,
            FishingMessageSettings? messageSettings = null)
        {
            var scoreCategoryLabel = FishingFormatHelper.FormatScoreCategory(tournament.PrimaryScoreCategory);
            variables["fishing_tournament_id"] = tournament.Id.ToString();
            variables["fishing_tournament_name"] = tournament.Name;
            variables["fishing_tournament_description"] = tournament.Description;
            variables["fishing_tournament_status"] = tournament.Status.ToString();
            variables["fishing_tournament_enabled"] = tournament.Enabled.ToString().ToLowerInvariant();
            variables["fishing_tournament_primary_score_category"] = tournament.PrimaryScoreCategory.ToString();
            variables["fishing_tournament_score_category_label"] = scoreCategoryLabel;
            variables["fishing_tournament_starts_at_utc"] = tournament.StartsAtUtc?.ToString("O") ?? string.Empty;
            variables["fishing_tournament_ends_at_utc"] = tournament.EndsAtUtc?.ToString("O") ?? string.Empty;

            variables["fishing_tournament_eligible_fish_count"] = eligibleFishNames.Count.ToString();
            variables["fishing_tournament_eligible_fish_names"] = string.Join(", ", eligibleFishNames);
            variables["fishing_tournament_eligible_fish_preview"] = string.Join(", ", eligibleFishNames.Take(3));
            variables["fishing_tournament_eligible_fish_over_three"] = (eligibleFishNames.Count > 3).ToString().ToLowerInvariant();

            // Group multi-point reward rows by (Placement, UserId) so a winner with multiple
            // point types appears once with all their combined rewards cleanly formatted.
            var groupedWinners = rewardWinners
                .GroupBy(w => (w.Placement, w.UserId))
                .OrderBy(g => g.Key.Placement)
                .Select(g =>
                {
                    var parts = new List<string>();
                    var spokenParts = new List<string>();
                    foreach (var ptGroup in g.Where(w => w.RewardAmount > 0).GroupBy(w => (w.PointTypeId, w.PointTypeName)))
                    {
                        var totalPts = ptGroup.Sum(w => w.RewardAmount);
                        var ptName = string.IsNullOrWhiteSpace(ptGroup.Key.PointTypeName) ? "Points" : ptGroup.Key.PointTypeName;
                        parts.Add($"{FishingFormatHelper.FormatCompactNumber(totalPts)} {ptName}");
                        spokenParts.Add($"{FishingFormatHelper.FormatSpokenNumber(totalPts)} {ptName}");
                    }
                    var totalGold = g.Sum(w => w.GoldAmount);
                    if (totalGold > 0)
                    {
                        parts.Add($"{FishingFormatHelper.FormatCompactNumber(totalGold)} Gold");
                        spokenParts.Add($"{FishingFormatHelper.FormatSpokenNumber(totalGold)} Gold");
                    }
                    return (
                        g.Key.Placement,
                        g.Key.UserId,
                        g.First().DisplayName,
                        RewardsText: string.Join(" + ", parts),
                        SpokenRewardsText: FishingFormatHelper.FormatSpokenList(spokenParts));
                })
                .ToList();

            var winnerNames = string.Join(", ", groupedWinners.Select(w => w.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase));
            var spokenWinnerNames = FishingFormatHelper.FormatSpokenList(groupedWinners.Select(w => w.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
            var rewardSummary = string.Join("; ", groupedWinners.Select(w =>
                string.IsNullOrWhiteSpace(w.RewardsText)
                    ? $"#{w.Placement} {w.DisplayName}"
                    : $"#{w.Placement} {w.DisplayName} won {w.RewardsText}"));

            variables["fishing_tournament_reward_winner_count"] = groupedWinners.Count.ToString();
            variables["fishing_tournament_reward_winner_names"] = winnerNames;
            variables["fishing_tournament_reward_winner_ids"] = string.Join(",", groupedWinners.Select(w => w.UserId).Distinct(StringComparer.OrdinalIgnoreCase));
            variables["fishing_tournament_reward_summary"] = rewardSummary;

            // Aggregate total rewards per recipient across all reward rules (including side-category rules
            // whose placement may differ from the primary podium rank).
            var rewardsByRecipient = rewardWinners
                .GroupBy(w => w.UserId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var parts = new List<string>();
                        var spokenParts = new List<string>();
                        foreach (var ptGroup in g.Where(w => w.RewardAmount > 0).GroupBy(w => (w.PointTypeId, w.PointTypeName)))
                        {
                            var totalPts = ptGroup.Sum(w => w.RewardAmount);
                            var ptName = string.IsNullOrWhiteSpace(ptGroup.Key.PointTypeName) ? "Points" : ptGroup.Key.PointTypeName;
                            parts.Add($"{FishingFormatHelper.FormatCompactNumber(totalPts)} {ptName}");
                            spokenParts.Add($"{FishingFormatHelper.FormatSpokenNumber(totalPts)} {ptName}");
                        }
                        var totalGold = g.Sum(w => w.GoldAmount);
                        if (totalGold > 0)
                        {
                            parts.Add($"{FishingFormatHelper.FormatCompactNumber(totalGold)} Gold");
                            spokenParts.Add($"{FishingFormatHelper.FormatSpokenNumber(totalGold)} Gold");
                        }
                        var username = g.First().DisplayName;
                        return (
                            Username: username,
                            RewardsText: string.Join(" + ", parts),
                            SpokenRewardsText: FishingFormatHelper.FormatSpokenList(spokenParts));
                    },
                    StringComparer.OrdinalIgnoreCase);

            // Build friendly podium lines (both chat and TTS-spoken) combining standings (score) and total recipient rewards
            var podium = podiumStandings ?? [];
            var medals = new[] { "🥇", "🥈", "🥉" };
            var podiumEntries = new List<(int Rank, string Username, string ScoreText, string RewardsText, string Line, string TtsLine)>();
            var includedUserIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (podium.Count > 0)
            {
                foreach (var s in podium.OrderBy(x => x.Rank))
                {
                    includedUserIds.Add(s.UserId);
                    var medal = s.Rank is >= 1 and <= 3 ? medals[s.Rank - 1] : $"#{s.Rank}";
                    var scoreText = FishingFormatHelper.FormatCompactNumber(s.Score);
                    rewardsByRecipient.TryGetValue(s.UserId, out var recipientReward);
                    var rewardsText = recipientReward.RewardsText ?? string.Empty;
                    var spokenRewardsText = recipientReward.SpokenRewardsText ?? string.Empty;
                    var line = string.IsNullOrWhiteSpace(rewardsText)
                        ? $"{medal} {s.DisplayName} ({scoreText})"
                        : $"{medal} {s.DisplayName} ({scoreText}) won {rewardsText}";
                    var ordinal = FishingFormatHelper.FormatSpokenOrdinal(s.Rank);
                    var ttsLine = string.IsNullOrWhiteSpace(spokenRewardsText)
                        ? $"{ordinal} goes to {s.DisplayName}."
                        : $"{ordinal} goes to {s.DisplayName}, winning {spokenRewardsText}.";
                    podiumEntries.Add((s.Rank, s.DisplayName, scoreText, rewardsText, line, ttsLine));
                }

                // Include any additional reward recipients who placed outside the primary podium (e.g. side-category winners)
                foreach (var kvp in rewardsByRecipient)
                {
                    if (includedUserIds.Contains(kvp.Key) || string.IsNullOrWhiteSpace(kvp.Value.RewardsText)) continue;
                    var line = $"🎁 {kvp.Value.Username} won {kvp.Value.RewardsText}";
                    var ttsLine = $"{kvp.Value.Username} also won {kvp.Value.SpokenRewardsText}.";
                    podiumEntries.Add((0, kvp.Value.Username, string.Empty, kvp.Value.RewardsText, line, ttsLine));
                }
            }
            else if (groupedWinners.Count > 0)
            {
                foreach (var w in groupedWinners.Take(3))
                {
                    var medal = w.Placement is >= 1 and <= 3 ? medals[w.Placement - 1] : $"#{w.Placement}";
                    var line = string.IsNullOrWhiteSpace(w.RewardsText)
                        ? $"{medal} {w.DisplayName}"
                        : $"{medal} {w.DisplayName} won {w.RewardsText}";
                    var ordinal = FishingFormatHelper.FormatSpokenOrdinal(w.Placement);
                    var ttsLine = string.IsNullOrWhiteSpace(w.SpokenRewardsText)
                        ? $"{ordinal} goes to {w.DisplayName}."
                        : $"{ordinal} goes to {w.DisplayName}, winning {w.SpokenRewardsText}.";
                    podiumEntries.Add((w.Placement, w.DisplayName, string.Empty, w.RewardsText, line, ttsLine));
                }
            }

            var podiumSummary = string.Join(" | ", podiumEntries.Select(e => e.Line));
            var ttsPodium = string.Join(" ", podiumEntries.Select(e => e.TtsLine));
            variables["fishing_tournament_podium_summary"] = podiumSummary;
            variables["fishing_tournament_tts_podium"] = ttsPodium;

            var placePrefixes = new[] { (1, "first"), (2, "second"), (3, "third") };
            var placeLines = new Dictionary<int, string>();
            foreach (var (rank, prefix) in placePrefixes)
            {
                var entry = podiumEntries.FirstOrDefault(e => e.Rank == rank);
                variables[$"fishing_tournament_{prefix}_user"] = entry.Username ?? string.Empty;
                variables[$"fishing_tournament_{prefix}_score"] = entry.ScoreText ?? string.Empty;
                variables[$"fishing_tournament_{prefix}_rewards"] = entry.RewardsText ?? string.Empty;
                placeLines[rank] = entry.Line ?? string.Empty;
            }

            var msgs = messageSettings ?? new FishingMessageSettings();
            var hasResults = podiumEntries.Count > 0 || groupedWinners.Count > 0;
            var endTemplate = hasResults ? msgs.TournamentEnd : msgs.TournamentEndNoWinners;
            var endMessage = FishingMessageSettings.Format(endTemplate,
                ("tournament", tournament.Name),
                ("category", scoreCategoryLabel),
                ("podium", podiumSummary),
                ("rewards", rewardSummary),
                ("winners", winnerNames),
                ("winnerCount", groupedWinners.Count.ToString()),
                ("first", placeLines[1]),
                ("second", placeLines[2]),
                ("third", placeLines[3])) ?? string.Empty;
            variables["fishing_tournament_end_message"] = endMessage;

            var ttsTemplate = hasResults ? msgs.TournamentEndTts : msgs.TournamentEndTtsNoWinners;
            var ttsMessage = FishingMessageSettings.Format(ttsTemplate,
                ("tournament", tournament.Name),
                ("category", scoreCategoryLabel),
                ("podium", ttsPodium),
                ("winners", spokenWinnerNames),
                ("winnerCount", groupedWinners.Count.ToString())) ?? string.Empty;
            variables["fishing_tournament_tts_message"] = ttsMessage;
        }

        private static List<TournamentStanding> CalculateStandings(List<TournamentCatchEntry> catches, FishingTournamentRewardRule rewardRule)
        {
            return CalculateStandings(catches, rewardRule.ScoreCategory, rewardRule.TargetFishTypeId);
        }

        private static List<TournamentStanding> CalculateStandings(List<TournamentCatchEntry> catches, FishingTournamentScoreCategory scoreCategory, Guid? targetFishTypeId = null)
        {
            IEnumerable<TournamentCatchEntry> scopedCatches = catches;

            if (scoreCategory == FishingTournamentScoreCategory.SpecificFish && targetFishTypeId.HasValue)
            {
                scopedCatches = scopedCatches.Where(c => c.FishTypeId == targetFishTypeId.Value);
            }

            var grouped = scopedCatches
                .GroupBy(c => c.UserId)
                .Select(group => new TournamentStanding
                {
                    UserId = group.Key,
                    Username = group.MaxBy(c => c.CaughtAt)!.Username,
                    CatchCount = group.Count(),
                    LastCaughtAtUtc = group.Max(c => c.CaughtAt),
                    Score = scoreCategory switch
                    {
                        FishingTournamentScoreCategory.Largest or FishingTournamentScoreCategory.SpecificFish => group.Max(c => c.Weight),
                        FishingTournamentScoreCategory.MostValuable => group.Max(c => c.GoldEarned),
                        FishingTournamentScoreCategory.Smallest => group.Min(c => c.Weight),
                        FishingTournamentScoreCategory.Average => group.Average(c => c.Weight),
                        FishingTournamentScoreCategory.MostCatches => group.Count(),
                        FishingTournamentScoreCategory.TotalWeight => group.Sum(c => c.Weight),
                        _ => 0
                    },
                    TotalStars = group.Sum(c => c.Stars)
                });

            return scoreCategory == FishingTournamentScoreCategory.Smallest
                ? [.. grouped.OrderBy(x => x.Score).ThenBy(x  => x.CatchCount).ThenBy(x => x.TotalStars)]
                : [.. grouped.OrderByDescending(x => x.Score).ThenBy(x => x.CatchCount).ThenBy(x => x.TotalStars)];
        }

        private static async Task<List<TournamentCatchEntry>> GetTournamentCatches(IUnitOfWork db, FishingTournament tournament, DateTime? settlementEndUtc, bool useLinkedCatchesOnly)
        {
            // Recorded tournament catches are self-contained snapshots, so they stay valid
            // even after the source FishCatch rows are purged.
            var recordedCatches = await db.FishingTournamentCatches
                .Find(link => link.FishingTournamentId == tournament.Id)
                .AsNoTracking()
                .Select(link => new TournamentCatchEntry(
                    link.UserId,
                    link.Username,
                    link.FishTypeId,
                    link.Stars,
                    link.Weight,
                    link.GoldEarned,
                    link.CaughtAt))
                .ToListAsync();

            if (recordedCatches.Count > 0)
            {
                return recordedCatches;
            }

            if (useLinkedCatchesOnly)
            {
                return [];
            }

            var startUtc = tournament.StartsAtUtc ?? DateTime.MinValue;
            var endUtc = settlementEndUtc ?? tournament.EndsAtUtc ?? DateTime.UtcNow;

            var hasEligibleFish = tournament.EligibleFish.Count > 0;
            var hasEligibleCategories = tournament.EligibleCategories.Count > 0;

            var query = db.FishCatches
                .Find(c => c.CaughtAt >= startUtc && c.CaughtAt <= endUtc)
                .AsNoTracking();

            // No fish and no categories selected means all fish are eligible (default behavior).
            if (hasEligibleFish || hasEligibleCategories)
            {
                var eligibleFishTypeIds = tournament.EligibleFish.Select(e => e.FishTypeId).ToHashSet();
                var eligibleCategorySet = tournament.EligibleCategories
                    .Select(e => e.Category)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var eligibleByCategoryFishTypeIds = new HashSet<Guid>();
                if (eligibleCategorySet.Count > 0)
                {
                    eligibleByCategoryFishTypeIds = await db.FishCategories
                        .Find(fc => eligibleCategorySet.Contains(fc.Category))
                        .Select(fc => fc.FishTypeId)
                        .Distinct()
                        .ToHashSetAsync();
                }

                query = query
                    .Where(c =>
                        (hasEligibleFish && eligibleFishTypeIds.Contains(c.FishTypeId)) ||
                        (hasEligibleCategories && eligibleByCategoryFishTypeIds.Contains(c.FishTypeId)));
            }

            return await query
                .Select(c => new TournamentCatchEntry(
                    c.UserId,
                    c.Username,
                    c.FishTypeId,
                    c.Stars,
                    c.Weight,
                    c.GoldEarned,
                    c.CaughtAt))
                .ToListAsync();
        }

        private sealed record TournamentCatchEntry(
            string UserId,
            string Username,
            Guid FishTypeId,
            int Stars,
            double Weight,
            int GoldEarned,
            DateTime CaughtAt);

        private sealed class TournamentStanding
        {
            public string UserId { get; set; } = string.Empty;
            public string Username { get; set; } = string.Empty;
            public int CatchCount { get; set; }
            public DateTime? LastCaughtAtUtc { get; set; }
            public int TotalStars { get; set; }
            public double Score { get; set; }
        }

        internal sealed class TournamentRewardWinner
        {
            public string UserId { get; set; } = string.Empty;
            public string Username { get; set; } = string.Empty;
            public string DisplayName { get => string.IsNullOrWhiteSpace(field) ? Username : field; set; } = string.Empty;
            public int Placement { get; set; }
            public Guid PointTypeId { get; set; }
            public string PointTypeName { get; set; } = string.Empty;
            public FishingTournamentScoreCategory ScoreCategory { get; set; }
            public FishingTournamentRewardKind RewardKind { get; set; }
            public long RewardAmount { get; set; }
            public long GoldAmount { get; set; }
        }

        public async Task DeleteFishingTournament(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var tournament = await db.FishingTournaments.GetByIdAsync(id);
            if (tournament == null)
            {
                return;
            }

            db.FishingTournaments.Remove(tournament);
            await db.SaveChangesAsync();

            var frenzyService = scope.ServiceProvider.GetService<IFishingFrenzyService>();
            if (frenzyService != null)
            {
                await frenzyService.StopFrenzyForTournamentAsync(id, announceInChat: false);
            }
        }

        #endregion

        #region Gold Management

        public async Task<FishingGold?> GetUserGold(string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishingGolds.Find(g => g.UserId == userId).FirstOrDefaultAsync();
        }

        public async Task<bool> AddGoldToUser(string userId, string username, int amount)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var gold = await db.FishingGolds.Find(g => g.UserId == userId).FirstOrDefaultAsync();
            var current = gold?.TotalGold ?? 0;
            var next = (long)current + amount;
            if (next < 0 || next > int.MaxValue)
            {
                return false;
            }

            if (gold == null)
            {
                gold = new FishingGold { UserId = userId, Username = username, TotalGold = (int)next };
                db.FishingGolds.Add(gold);
            }
            else
            {
                gold.TotalGold = (int)next;
                gold.Username = username;
            }
            await db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoveGoldFromUser(string userId, int amount)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var gold = await db.FishingGolds.Find(g => g.UserId == userId).FirstOrDefaultAsync();
            if (gold != null && amount >= 0 && gold.TotalGold >= amount)
            {
                gold.TotalGold -= amount;
                await db.SaveChangesAsync();
                return true;
            }
            return false;
        }

        public async Task SetUserGold(string userId, string username, int amount)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var gold = await db.FishingGolds.Find(g => g.UserId == userId).FirstOrDefaultAsync();
            if (gold == null)
            {
                gold = new FishingGold { UserId = userId, Username = username, TotalGold = amount };
                db.FishingGolds.Add(gold);
            }
            else
            {
                gold.TotalGold = amount;
                gold.Username = username;
            }
            await db.SaveChangesAsync();
        }

        public async Task<List<FishingGold>> GetAllPlayersWithGold()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishingGolds.GetAsync(orderBy: q => q.OrderBy(g => g.Username));
        }

        #endregion

        #region Settings

        public async Task<FishingSettings?> GetSettings()
        {
            lock (_cacheLock)
            {
                if (_cachedSettings != null)
                {
                    return _cachedSettings.Clone();
                }
            }

            await _settingsInitLock.WaitAsync();
            try
            {
                long generation;
                lock (_cacheLock)
                {
                    if (_cachedSettings != null)
                    {
                        return _cachedSettings.Clone();
                    }
                    generation = _settingsCacheGeneration;
                }

                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var settings = await db.FishingSettings.Query().OrderBy(s => s.Id).FirstOrDefaultAsync();
                if (settings == null)
                {
                    settings = new FishingSettings();
                    db.FishingSettings.Add(settings);
                    await db.SaveChangesAsync();
                }
                else if (settings.CastAnimationMs <= 0)
                {
                    settings.CastAnimationMs = 1600;
                }
                settings.PersonSharePercents = await LoadPersonSharesAsync();

                lock (_cacheLock)
                {
                    if (_settingsCacheGeneration == generation)
                    {
                        _cachedSettings = settings;
                    }
                }
                return settings.Clone();
            }
            finally
            {
                _settingsInitLock.Release();
            }
        }

        private async Task<IReadOnlyDictionary<string, int>> LoadPersonSharesAsync()
        {
            if (_peopleFishStore == null) return new Dictionary<string, int>();
            var people = await _peopleFishStore.LoadAsync();
            return people.Roles.Where(r => r.Value.Enabled).ToDictionary(r => r.Key, r => r.Value.SharePercent);
        }

        public async Task UpdateSettings(FishingSettings settings)
        {
            if (!FishingRarityThresholdRules.TryValidateThresholdOrder(settings, out var thresholdValidationMessage))
            {
                throw new InvalidOperationException(thresholdValidationMessage);
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.FishingSettings.Update(settings);
            await db.SaveChangesAsync();
            InvalidateCache();
        }

        #endregion

        #region Admin Operations

        public async Task ResetAllUserData()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // FishingTournamentCatches keep their own snapshot of the catch data, so tournament
            // history survives this (the FK is set to null by the database).
            await db.FishCatches.ExecuteDeleteAllAsync();

            // Remove all user gold records
            await db.FishingGolds.ExecuteDeleteAllAsync();

            // Remove all user boosts (purchased items)
            await db.UserFishingBoosts.ExecuteDeleteAllAsync();

            // Remove all user snap history records
            await db.FishingSnapEvents.ExecuteDeleteAllAsync();

            await db.FishingRepairEvents.ExecuteDeleteAllAsync();
        }

        public async Task<int> SyncAllFishRarities()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var settings = await GetSettings();
            if (settings == null)
            {
                throw new InvalidOperationException("Fishing settings not found");
            }

            // People fish take their rarity from the role settings, not from gold.
            var allFish = (await db.FishTypes.GetAllAsync()).Where(f => f.PersonUserId == null).ToList();
            var updateCount = 0;

            foreach (var fish in allFish)
            {
                var oldRarity = fish.Rarity;
                var newRarity = FishingRarityThresholdRules.CalculateRarityFromGold(fish.BaseGold, settings);

                if (oldRarity != newRarity)
                {
                    fish.Rarity = newRarity;
                    updateCount++;
                }
            }

            if (updateCount > 0)
            {
                await db.SaveChangesAsync();
                InvalidateCache();
            }

            return updateCount;
        }

        public async Task<int> CleanOrphanedTournamentCategories()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var categoryQuery = db.FishCategories.Query();
            var orphaned = await db.FishingTournamentEligibleCategories
                .Find(ec => !categoryQuery.Any(fc => fc.Category == ec.Category))
                .ToListAsync();

            if (orphaned.Count > 0)
            {
                db.FishingTournamentEligibleCategories.RemoveRange(orphaned);
                await db.SaveChangesAsync();
            }

            return orphaned.Count;
        }

        private FishRarity CalculateRarityFromGold(int baseGold, FishingSettings settings)
        {
            return FishingRarityThresholdRules.CalculateRarityFromGold(baseGold, settings);
        }

        #endregion
    }
}
