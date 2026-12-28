using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Hubs;
using PenguinTwitchBot.Bot.Notifications;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public class FishingGameplayService : IFishingGameplayService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FishingGameplayService> _logger;
        private readonly IHubContext<MainHub> _hubContext;
        private readonly IFishingService _fishingService;
        private readonly IFishingInventoryService _inventoryService;
        private readonly IFishingFrenzyService? _frenzyService;
        private readonly IPointsSystem? _pointsSystem;
        private readonly IWebSocketMessenger? _webSocketMessenger;
        private readonly IServiceBackbone? _serviceBackbone;
        private readonly IFishingMessageSettingsService? _messageSettingsService;

        private readonly ConcurrentDictionary<Guid, DateTime> _lastLeadAnnouncementByTournament = new();
        private readonly ConcurrentDictionary<Guid, byte> _settledDeferredCatchIds = new();
        private readonly ConcurrentQueue<Guid> _settledDeferredCatchOrder = new();

        public FishingGameplayService(
            IServiceScopeFactory scopeFactory,
            ILogger<FishingGameplayService> logger,
            IHubContext<MainHub> hubContext,
            IFishingService fishingService,
            IFishingInventoryService inventoryService,
            IFishingFrenzyService? frenzyService = null,
            IPointsSystem? pointsSystem = null,
            IWebSocketMessenger? webSocketMessenger = null,
            IServiceBackbone? serviceBackbone = null,
            IFishingMessageSettingsService? messageSettingsService = null)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _hubContext = hubContext;
            _fishingService = fishingService;
            _inventoryService = inventoryService;
            _frenzyService = frenzyService;
            _pointsSystem = pointsSystem;
            _webSocketMessenger = webSocketMessenger;
            _serviceBackbone = serviceBackbone;
            _messageSettingsService = messageSettingsService;
        }

        public const string CatchPersistedErrorKey = "FishingCatchPersisted";

        public Task<FishingAttemptResult> PerformFishingAttempt(string userId, string username)
            => PerformFishingAttempt(userId, username, deferRewards: false);

        public async Task<FishingAttemptResult> PerformFishingAttempt(string userId, string username, bool deferRewards)
        {
            // These reads are independent of each other, so fetch them concurrently.
            var fishTypesTask = _fishingService.GetAllFishTypes();
            var settingsTask = _fishingService.GetSettings();
            var userBoostsTask = _inventoryService.GetUserEquippedItems(userId);
            await Task.WhenAll(fishTypesTask, settingsTask, userBoostsTask);

            // Only get enabled fish types
            var fishTypes = fishTypesTask.Result.Where(f => f.Enabled).ToList();

            if (fishTypes.Count == 0)
            {
                throw new InvalidOperationException("No enabled fish types available");
            }

            var settings = settingsTask.Result;
            var userBoosts = userBoostsTask.Result;

            var lineSnapChance = NormalizeChance(settings?.LineSnapChance, FishingSettings.DefaultLineSnapChance);
            var rodSnapChance = NormalizeChance(settings?.RodSnapChance, FishingSettings.DefaultRodSnapChance);
            var reelJamChance = NormalizeChance(settings?.ReelJamChance, FishingSettings.DefaultReelJamChance);
            var tackleBoxLostChance = NormalizeChance(settings?.TackleBoxLostChance, FishingSettings.DefaultTackleBoxLostChance);
            var netBreakChance = NormalizeChance(settings?.NetBreakChance, FishingSettings.DefaultNetBreakChance);

            var equippedBySlot = userBoosts
                .Where(b => b.ShopItem?.EquipmentSlot.HasValue == true)
                .GroupBy(b => b.ShopItem!.EquipmentSlot!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(b => b.PurchasedAt).ThenByDescending(b => b.Id).First());

            // 1. Reel Jam Check (only if reel is equipped, not broken, and breaking is not disabled)
            if (equippedBySlot.TryGetValue(EquipmentSlot.Reel, out var equippedReel) &&
                equippedReel.ShopItem?.DisableBreaking != true &&
                !equippedReel.IsBroken &&
                StaticTools.NextDouble() < reelJamChance)
            {
                var snapEvent = await _inventoryService.ConsumeItemsOnReelJam(userId, username);

                try
                {
                    await _hubContext.Clients.All.SendAsync("ReceiveFishCatch", new
                    {
                        Id = Guid.Empty,
                        UserId = userId,
                        Username = username,
                        FishTypeId = Guid.Empty,
                        FishName = "REEL JAMMED",
                        FishRarity = "Accident",
                        FishImageFileName = "",
                        Stars = 0,
                        Weight = 0.0,
                        GoldEarned = 0,
                        CaughtAt = DateTime.UtcNow,
                        IsReelJammed = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to broadcast jammed reel event via SignalR");
                }

                return new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.ReelJammed,
                    LostEquipmentSlots = new List<EquipmentSlot> { EquipmentSlot.Reel },
                    SnapEvent = snapEvent
                };
            }

            // 2. Tackle Box Lost Check
            if (equippedBySlot.TryGetValue(EquipmentSlot.TackleBox, out var equippedTackleBox) &&
                equippedTackleBox.ShopItem?.DisableBreaking != true &&
                !equippedTackleBox.IsBroken &&
                StaticTools.NextDouble() < tackleBoxLostChance)
            {
                var snapEvent = await _inventoryService.ConsumeItemsOnTackleBoxLost(userId, username);

                try
                {
                    await _hubContext.Clients.All.SendAsync("ReceiveFishCatch", new
                    {
                        Id = Guid.Empty,
                        UserId = userId,
                        Username = username,
                        FishTypeId = Guid.Empty,
                        FishName = "TACKLE BOX LOST",
                        FishRarity = "Accident",
                        FishImageFileName = "",
                        Stars = 0,
                        Weight = 0.0,
                        GoldEarned = 0,
                        CaughtAt = DateTime.UtcNow,
                        IsTackleBoxLost = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to broadcast tackle box lost event via SignalR");
                }

                return new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.TackleBoxLost,
                    LostEquipmentSlots = new List<EquipmentSlot> { EquipmentSlot.TackleBox },
                    SnapEvent = snapEvent
                };
            }

            // 3. Net Break Check
            if (equippedBySlot.TryGetValue(EquipmentSlot.Net, out var equippedNet) &&
                equippedNet.ShopItem?.DisableBreaking != true &&
                !equippedNet.IsBroken &&
                StaticTools.NextDouble() < netBreakChance)
            {
                var snapEvent = await _inventoryService.ConsumeItemsOnNetBreak(userId, username);

                try
                {
                    await _hubContext.Clients.All.SendAsync("ReceiveFishCatch", new
                    {
                        Id = Guid.Empty,
                        UserId = userId,
                        Username = username,
                        FishTypeId = Guid.Empty,
                        FishName = "NET BROKEN",
                        FishRarity = "Accident",
                        FishImageFileName = "",
                        Stars = 0,
                        Weight = 0.0,
                        GoldEarned = 0,
                        CaughtAt = DateTime.UtcNow,
                        IsNetBroken = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to broadcast net broken event via SignalR");
                }

                return new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.NetBroken,
                    LostEquipmentSlots = new List<EquipmentSlot> { EquipmentSlot.Net },
                    SnapEvent = snapEvent
                };
            }

            // 4. Rod Snap Check
            var canRodSnap = (!equippedBySlot.TryGetValue(EquipmentSlot.Rod, out var equippedRod) ||
                (equippedRod.ShopItem?.DisableBreaking != true && !equippedRod.IsBroken));

            if (canRodSnap && StaticTools.NextDouble() < rodSnapChance)
            {
                var snapEvent = await _inventoryService.ConsumeItemsOnRodSnap(userId, username);

                try
                {
                    await _hubContext.Clients.All.SendAsync("ReceiveFishCatch", new
                    {
                        Id = Guid.Empty,
                        UserId = userId,
                        Username = username,
                        FishTypeId = Guid.Empty,
                        FishName = "ROD SNAPPED",
                        FishRarity = "Accident",
                        FishImageFileName = "",
                        Stars = 0,
                        Weight = 0.0,
                        GoldEarned = 0,
                        CaughtAt = DateTime.UtcNow,
                        IsLineSnapped = true,
                        IsRodSnapped = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to broadcast snapped rod event via SignalR");
                }

                return new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.RodSnapped,
                    LostEquipmentSlots = new List<EquipmentSlot>
                    {
                        EquipmentSlot.Rod,
                        EquipmentSlot.Line,
                        EquipmentSlot.Hook
                    },
                    SnapEvent = snapEvent
                };
            }

            // 5. Line Snap Check
            var canLineSnap = (!equippedBySlot.TryGetValue(EquipmentSlot.Line, out var equippedLine) ||
                (equippedLine.ShopItem?.DisableBreaking != true && !equippedLine.IsBroken));

            if (canLineSnap && StaticTools.NextDouble() < lineSnapChance)
            {
                var snapEvent = await _inventoryService.ConsumeItemsOnLineSnap(userId, username);

                try
                {
                    await _hubContext.Clients.All.SendAsync("ReceiveFishCatch", new
                    {
                        Id = Guid.Empty,
                        UserId = userId,
                        Username = username,
                        FishTypeId = Guid.Empty,
                        FishName = "LINE SNAPPED",
                        FishRarity = "Accident",
                        FishImageFileName = "",
                        Stars = 0,
                        Weight = 0.0,
                        GoldEarned = 0,
                        CaughtAt = DateTime.UtcNow,
                        IsLineSnapped = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to broadcast snapped line event via SignalR");
                }

                return new FishingAttemptResult
                {
                    Outcome = FishingAttemptOutcome.LineSnapped,
                    LostEquipmentSlots = new List<EquipmentSlot> { EquipmentSlot.Line, EquipmentSlot.Hook },
                    SnapEvent = snapEvent
                };
            }

            var activeBoosts = userBoosts.Where(b => !b.IsBroken).ToList();
            var activeFrenzy = _frenzyService?.GetActiveFrenzy();
            var result = await LandCatchAsync(userId, username, fishTypes, settings, activeBoosts, activeFrenzy, deferRewards, isExtra: false);

            try
            {
                await _inventoryService.ConsumeItemUses(userId, userBoosts.Select(b => b.Id));
                var repairMultiplier = settings?.RepairCostMultiplier ?? 0.0;
                result.BrokenItems = await _inventoryService.ConsumeItemDurability(userId, userBoosts.Select(b => b.Id), repairMultiplier);
            }
            catch (Exception postPersistEx)
            {
                postPersistEx.Data[CatchPersistedErrorKey] = true;
                throw;
            }

            var extraChance = FishingCalculations.GetEventChance(settings?.ExtraCatchChance, activeBoosts, FishingBoostType.ExtraCatchChance);
            if (FishingCalculations.RollEvent(extraChance))
            {
                var progress = new SavedCatchProgress();
                try
                {
                    var extra = await LandCatchAsync(userId, username, fishTypes, settings, activeBoosts, activeFrenzy, deferRewards, isExtra: true, progress);
                    extra.TriggeredBoosts.InsertRange(0, FishingCalculations.GetEventBoostAttributions(activeBoosts, FishingBoostType.ExtraCatchChance, "Extra catch"));
                    result.ExtraCatch = extra;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Extra catch failed for {Username}; keeping the main catch", username);
                    if (progress.Saved != null)
                    {
                        result.ExtraCatch = await RecoverSavedCatchAsync(progress, userId, username, deferRewards);
                    }
                }
            }

            return result;
        }

        private async Task<FishingAttemptResult> RecoverSavedCatchAsync(SavedCatchProgress progress, string userId, string username, bool deferRewards)
        {
            var rewards = progress.Rewards;
            if (!deferRewards && !progress.Paid)
            {
                try
                {
                    rewards = await AwardDeferredCatchRewardsAsync(progress.Saved!.Id, userId, username, progress.Saved.GoldEarned, rewards);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Could not pay the saved extra catch {CatchId}", progress.Saved!.Id);
                    rewards = [];
                }
            }

            // Deferred catches are paid by the caller once the overlay shows them.
            return new FishingAttemptResult { FishCatch = progress.Saved, IsExtraCatch = true, EatenFish = progress.EatenFish, PointRewardsAwarded = rewards };
        }

        private sealed class SavedCatchProgress
        {
            public FishCatch? Saved { get; set; }
            public FishType? EatenFish { get; set; }
            public List<FishingPointRewardAwarded> Rewards { get; set; } = [];
            public bool Paid { get; set; }
        }

        private async Task<FishingAttemptResult> LandCatchAsync(
            string userId,
            string username,
            List<FishType> fishTypes,
            FishingSettings? settings,
            List<UserFishingBoost> activeBoosts,
            FishingFrenzyState? activeFrenzy,
            bool deferRewards,
            bool isExtra,
            SavedCatchProgress? progress = null)
        {
            var selection = FishingCalculations.SelectRandomFishWithDetails(fishTypes, settings, activeBoosts, activeFrenzy);
            var fishType = selection.Fish;
            var triggeredBoosts = selection.TriggeredBoosts;

            FishType? eatenFish = null;
            var predatorChance = FishingCalculations.GetEventChance(settings?.PredatorChance, activeBoosts, FishingBoostType.PredatorChance);
            if (FishingCalculations.RollEvent(predatorChance) &&
                FishingCalculations.TrySelectPredator(fishTypes, fishType, settings, activeBoosts, activeFrenzy) is { } predator)
            {
                eatenFish = fishType;
                fishType = predator;
                triggeredBoosts.AddRange(FishingCalculations.GetEventBoostAttributions(activeBoosts, FishingBoostType.PredatorChance, "Predator"));
            }

            var stars = FishingCalculations.CalculateStars(fishType, activeBoosts);
            var weight = FishingCalculations.CalculateWeight(fishType, stars, activeBoosts);
            var gold = FishingCalculations.CalculateGold(fishType, stars, weight);
            triggeredBoosts.AddRange(FishingCalculations.GetWeightBoostAttributions(activeBoosts));

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Lightweight prior-record checks for New Dex, Personal Best, and Server Record callouts
            var priorUserStats = await db.FishCatches
                .Find(c => c.UserId == userId && c.FishTypeId == fishType.Id)
                .GroupBy(_ => 1)
                .OrderBy(g => g.Key)
                .Select(g => new { Count = g.Count(), MaxWeight = g.Max(c => c.Weight) })
                .FirstOrDefaultAsync();

            var isNewSpecies = priorUserStats == null || priorUserStats.Count == 0;
            var previousBestWeight = priorUserStats?.MaxWeight;
            var isPersonalBest = !isNewSpecies && previousBestWeight.HasValue && weight > previousBestWeight.Value;

            var priorServerMaxWeight = await db.FishCatches
                .Find(c => c.FishTypeId == fishType.Id)
                .Select(c => (double?)c.Weight)
                .MaxAsync();

            var isServerRecord = priorServerMaxWeight.HasValue && weight > priorServerMaxWeight.Value;

            var fishCatch = new FishCatch
            {
                UserId = userId,
                Username = username,
                FishTypeId = fishType.Id,
                Stars = stars,
                Weight = weight,
                GoldEarned = gold,
                CaughtAt = DateTime.UtcNow,
                FrenzyActive = activeFrenzy != null,
                BoostModeActive = settings?.BoostMode == true,
                IsExtraCatch = isExtra,
                EatenFishTypeId = eatenFish?.Id
            };

            db.FishCatches.Add(fishCatch);
            await db.SaveChangesAsync();

            try
            {
            fishCatch.FishType = fishType;
            progress?.Saved = fishCatch;
            progress?.EatenFish = eatenFish;
            var fishCategoryNames = fishType.Categories.Select(c => c.Category).ToList();

            // Rewards come before tournament work so a catch that fails later is never left unpaid.
            // With deferRewards (registered overlay), gold and points wait until the overlay shows the fish.
            var pointRewardsAwarded = await CalculatePlannedCatchPointRewardsAsync(
                fishType.Rarity, fishCategoryNames, stars, weight, gold, isNewSpecies, isPersonalBest, settings);
            progress?.Rewards = pointRewardsAwarded;
            if (!deferRewards)
            {
                await _fishingService.AddGoldToUser(userId, username, gold);
                pointRewardsAwarded = await CreditCatchPointRewardsAsync(userId, pointRewardsAwarded);
                progress?.Rewards = pointRewardsAwarded;
                progress?.Paid = true;
            }

            var activeTournaments = await db.FishingTournaments.Query()
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.EligibleFish)
                .Include(t => t.EligibleCategories)
                .Where(t => t.Enabled && t.Status == FishingTournamentStatus.Active)
                .Where(t => t.StartsAtUtc == null || t.StartsAtUtc <= fishCatch.CaughtAt)
                .Where(t => t.EndsAtUtc == null || t.EndsAtUtc >= fishCatch.CaughtAt)
                .ToListAsync();

            var matchedTournaments = new List<FishingTournamentCatchSummary>();

            if (activeTournaments.Count > 0)
            {
                var eligibleTournaments = activeTournaments
                    .Where(t => FishingCalculations.IsFishEligible(t, fishType.Id, fishCategoryNames))
                    .ToList();

                if (eligibleTournaments.Count > 0)
                {
                    // Snapshot previous #1 leader per eligible tournament before recording this catch
                    var previousLeaderByTournament = new Dictionary<Guid, (string UserId, string DisplayName)?>();
                    foreach (var tournament in eligibleTournaments)
                    {
                        try
                        {
                            var prevTop = (await _fishingService.GetFishingTournamentStandings(tournament.Id, 1)).FirstOrDefault();
                            previousLeaderByTournament[tournament.Id] = prevTop != null
                                ? (prevTop.UserId, prevTop.DisplayName)
                                : null;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to read prior tournament standings for {TournamentId}; continuing catch processing", tournament.Id);
                        }
                    }

                    foreach (var tournament in eligibleTournaments)
                    {
                        db.FishingTournamentCatches.Add(new FishingTournamentCatch
                        {
                            FishingTournamentId = tournament.Id,
                            FishCatchId = fishCatch.Id,
                            UserId = fishCatch.UserId,
                            Username = fishCatch.Username,
                            FishTypeId = fishCatch.FishTypeId,
                            Stars = fishCatch.Stars,
                            Weight = fishCatch.Weight,
                            GoldEarned = fishCatch.GoldEarned,
                            CaughtAt = fishCatch.CaughtAt
                        });
                    }
                    await db.SaveChangesAsync();

                    foreach (var tournament in eligibleTournaments)
                    {
                        try
                        {
                            var newStandings = await _fishingService.GetFishingTournamentStandings(tournament.Id, 10);
                            var playerStanding = newStandings.FirstOrDefault(s => s.UserId == userId);
                            if (playerStanding == null) continue;

                            var prevLeader = previousLeaderByTournament.GetValueOrDefault(tournament.Id);
                            var tookLead = playerStanding.Rank == 1 &&
                                (prevLeader == null || !string.Equals(prevLeader.Value.UserId, userId, StringComparison.OrdinalIgnoreCase));

                            matchedTournaments.Add(new FishingTournamentCatchSummary
                            {
                                TournamentId = tournament.Id,
                                TournamentName = tournament.Name,
                                NewRank = playerStanding.Rank,
                                IsLeader = playerStanding.Rank == 1,
                                TookLead = tookLead,
                                PreviousLeaderUsername = tookLead ? prevLeader?.DisplayName : null,
                                Score = playerStanding.Score
                            });

                            if (tookLead)
                            {
                                await BroadcastTournamentLeadChangeAsync(tournament.Name, playerStanding.DisplayName, prevLeader?.DisplayName, playerStanding.Score, settings);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to enrich post-catch standings for tournament {TournamentId}; continuing catch processing", tournament.Id);
                        }
                    }

                    await BroadcastTournamentUpdateAsync();
                }
            }

            // Broadcast the new catch to all connected clients via SignalR
            try
            {
                await _hubContext.Clients.All.SendAsync("ReceiveFishCatch", new
                {
                    fishCatch.Id,
                    fishCatch.UserId,
                    fishCatch.Username,
                    fishCatch.FishTypeId,
                    FishName = fishType.Name,
                    FishRarity = fishType.Rarity.ToString(),
                    FishImageFileName = fishType.ImageFileName,
                    fishCatch.Stars,
                    fishCatch.Weight,
                    fishCatch.GoldEarned,
                    fishCatch.CaughtAt
                });
            }
            catch (Exception ex)
            {
                // Log but don't fail the fishing attempt if SignalR broadcast fails
                _logger.LogError(ex, "Failed to broadcast fish catch via SignalR");
            }

            return new FishingAttemptResult
            {
                Outcome = FishingAttemptOutcome.CaughtFish,
                FishCatch = fishCatch,
                IsNewSpecies = isNewSpecies,
                IsPersonalBest = isPersonalBest,
                PreviousBestWeight = previousBestWeight,
                IsServerRecord = isServerRecord,
                PreviousServerRecordWeight = priorServerMaxWeight,
                IsFrenzyBonus = selection.WasFrenzyInfluenced,
                ActiveFrenzyName = activeFrenzy?.Name,
                TriggeredBoosts = triggeredBoosts,
                MatchedTournaments = matchedTournaments,
                PointRewardsAwarded = pointRewardsAwarded,
                IsExtraCatch = isExtra,
                EatenFish = eatenFish
            };
            }
            catch (Exception postPersistEx)
            {
                postPersistEx.Data[CatchPersistedErrorKey] = true;
                throw;
            }
        }

        public async Task<List<FishingPointRewardAwarded>> AwardDeferredCatchRewardsAsync(
            Guid catchId,
            string userId,
            string username,
            int gold,
            IReadOnlyList<FishingPointRewardAwarded> plannedPointRewards)
        {
            if (catchId != Guid.Empty)
            {
                if (!_settledDeferredCatchIds.TryAdd(catchId, 0))
                {
                    return plannedPointRewards.ToList();
                }

                _settledDeferredCatchOrder.Enqueue(catchId);
                while (_settledDeferredCatchOrder.Count > 2048 && _settledDeferredCatchOrder.TryDequeue(out var oldest))
                {
                    _settledDeferredCatchIds.TryRemove(oldest, out _);
                }
            }

            if (gold > 0)
            {
                try
                {
                    await _fishingService.AddGoldToUser(userId, username, gold);
                }
                catch
                {
                    // Nothing was paid, so a retry must be allowed to pay it.
                    _settledDeferredCatchIds.TryRemove(catchId, out _);
                    throw;
                }
            }

            return await CreditCatchPointRewardsAsync(userId, plannedPointRewards);
        }

        private async Task<List<FishingPointRewardAwarded>> CalculatePlannedCatchPointRewardsAsync(
            FishRarity rarity,
            List<string> categories,
            int stars,
            double weight,
            int gold,
            bool isNewSpecies,
            bool isPersonalBest,
            FishingSettings? settings)
        {
            var planned = new List<FishingPointRewardAwarded>();
            if (_pointsSystem == null || string.IsNullOrWhiteSpace(settings?.CatchRewardsJson))
            {
                return planned;
            }

            var rules = FishingCatchRewardCalculator.ParseRules(settings.CatchRewardsJson);
            if (rules.Count == 0)
            {
                return planned;
            }

            // Sum amounts by PointTypeId so multiple matching rules on the same PointType make one clean credit.
            var totalsByPointType = new Dictionary<Guid, long>();
            foreach (var rule in rules)
            {
                var amount = FishingCatchRewardCalculator.EvaluateRule(
                    rule, rarity, categories, stars, weight, gold, isNewSpecies, isPersonalBest);
                if (amount <= 0) continue;

                totalsByPointType[rule.PointTypeId] = totalsByPointType.GetValueOrDefault(rule.PointTypeId) + amount;
            }

            if (totalsByPointType.Count == 0)
            {
                return planned;
            }

            Dictionary<Guid, string> pointTypes;
            try
            {
                pointTypes = (await _pointsSystem.GetPointTypes()).ToDictionary(p => p.Id, p => p.Name);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to look up point type names for built-in fishing catch rewards; falling back to generic names");
                pointTypes = new Dictionary<Guid, string>();
            }

            foreach (var (pointTypeId, amount) in totalsByPointType)
            {
                planned.Add(new FishingPointRewardAwarded
                {
                    PointTypeId = pointTypeId,
                    PointTypeName = pointTypes.GetValueOrDefault(pointTypeId, "Points"),
                    Amount = amount
                });
            }

            return planned;
        }

        private async Task<List<FishingPointRewardAwarded>> CreditCatchPointRewardsAsync(
            string userId,
            IReadOnlyList<FishingPointRewardAwarded> plannedRewards)
        {
            var awarded = new List<FishingPointRewardAwarded>();
            if (_pointsSystem == null || plannedRewards.Count == 0)
            {
                return awarded;
            }

            foreach (var reward in plannedRewards)
            {
                if (reward.Amount <= 0) continue;
                try
                {
                    await _pointsSystem.AddPointsByUserId(userId, reward.PointTypeId, reward.Amount);
                    awarded.Add(reward);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to award built-in fishing catch reward {Amount} of point type {PointTypeId} to {UserId}",
                        reward.Amount, reward.PointTypeId, userId);
                }
            }

            return awarded;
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

        private async Task BroadcastTournamentLeadChangeAsync(
            string tournamentName,
            string newLeader,
            string? previousLeader,
            double score,
            FishingSettings? settings)
        {
            if (_webSocketMessenger != null)
            {
                try
                {
                    await _webSocketMessenger.AddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(new
                    {
                        tournamentLeadChange = new
                        {
                            tournamentName,
                            newLeader,
                            previousLeader = previousLeader ?? "",
                            score
                        }
                    }));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to broadcast tournament lead change via WebSocket");
                }
            }

            if (_serviceBackbone != null && settings?.AnnounceTournamentLeadChanges == true)
            {
                var key = Guid.Empty; // Fallback rate-limit key per tournament name hash
                var now = DateTime.UtcNow;
                var hashGuid = new Guid(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(tournamentName)));
                key = hashGuid;

                var lastSent = _lastLeadAnnouncementByTournament.GetOrAdd(key, DateTime.MinValue);
                if ((now - lastSent).TotalSeconds >= 15)
                {
                    _lastLeadAnnouncementByTournament[key] = now;
                    try
                    {
                        var msgs = _messageSettingsService != null ? await _messageSettingsService.GetAsync() : new FishingMessageSettings();
                        var msg = string.IsNullOrWhiteSpace(previousLeader)
                            ? FishingMessageSettings.Format(msgs.TournamentFirstLeader,
                                ("leader", newLeader), ("tournament", tournamentName), ("score", score.ToString("N2")))
                            : FishingMessageSettings.Format(msgs.TournamentLeadChange,
                                ("leader", newLeader), ("previousLeader", previousLeader), ("tournament", tournamentName), ("score", score.ToString("N2")));
                        if (!string.IsNullOrWhiteSpace(msg))
                        {
                            await _serviceBackbone.SendChatMessage(msg);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to send tournament lead change chat announcement");
                    }
                }
            }
        }

        private static double NormalizeChance(double? chance, double defaultChance) =>
            chance.HasValue && !double.IsNaN(chance.Value) && !double.IsInfinity(chance.Value) && chance.Value >= 0 && chance.Value <= 1
                ? chance.Value
                : defaultChance;
    }
}
