using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public partial class FishingAnalyticsService : IFishingAnalyticsService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IFishingService _fishingService;
        private readonly IFishingHabitsService _habitsService;

        public FishingAnalyticsService(
            IServiceScopeFactory scopeFactory, 
            IFishingService fishingService,
            IFishingHabitsService habitsService)
        {
            _scopeFactory = scopeFactory;
            _fishingService = fishingService;
            _habitsService = habitsService;
        }

        public async Task<FishingSimulationResult> SimulateFishing(int iterations, List<Guid> shopItemIds)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var settings = await _fishingService.GetSettings() ?? new FishingSettings();
            var boostModeActive = settings.BoostMode;
            var boostModeMultiplier = settings.BoostModeRarityMultiplier;

            var result = new FishingSimulationResult
            {
                TotalIterations = iterations,
                BoostModeUsed = boostModeActive,
                BoostModeMultiplier = boostModeMultiplier
            };

            foreach (FishRarity rarity in Enum.GetValues(typeof(FishRarity)))
            {
                result.RarityCounts[rarity] = 0;
            }
            result.StarCounts[1] = 0;
            result.StarCounts[2] = 0;
            result.StarCounts[3] = 0;

            var fishTypes = await context.FishTypes.AsNoTracking().Include(f => f.Categories).Where(f => f.Enabled).ToListAsync();
            if (!fishTypes.Any())
            {
                throw new InvalidOperationException("No fish types available for simulation");
            }

            var shopItems = await context.FishingShopItems
                .AsNoTracking()
                .Where(i => shopItemIds.Contains(i.Id))
                .ToListAsync();

            var mockBoosts = shopItems.Select(item => new UserFishingBoost
            {
                UserId = "simulation",
                ShopItemId = item.Id,
                ShopItem = item,
                IsEquipped = true,
                RemainingUses = item.MaxUses ?? -1,
                CurrentDurability = item.MaxDurability.HasValue ? (double)item.MaxDurability.Value : null
            }).ToList();

            result.ItemsUsed = shopItems.Select(i => i.Name).ToList();

            var simulationSettings = new FishingSettings
            {
                BoostMode = boostModeActive,
                BoostModeRarityMultiplier = boostModeMultiplier,
                LineSnapChance = settings.LineSnapChance,
                RodSnapChance = settings.RodSnapChance,
                ReelJamChance = settings.ReelJamChance,
                TackleBoxLostChance = settings.TackleBoxLostChance,
                NetBreakChance = settings.NetBreakChance,
                RepairCostMultiplier = settings.RepairCostMultiplier,
                RarityUncommonThreshold = settings.RarityUncommonThreshold,
                RarityRareThreshold = settings.RarityRareThreshold,
                RarityEpicThreshold = settings.RarityEpicThreshold,
                RarityLegendaryThreshold = settings.RarityLegendaryThreshold,
                RarityMythicalThreshold = settings.RarityMythicalThreshold
            };

            var lineSnapChance = Math.Clamp(settings.LineSnapChance, 0.0, 1.0);
            var rodSnapChance = Math.Clamp(settings.RodSnapChance, 0.0, 1.0);
            var reelJamChance = Math.Clamp(settings.ReelJamChance, 0.0, 1.0);
            var tackleBoxLostChance = Math.Clamp(settings.TackleBoxLostChance, 0.0, 1.0);
            var netBreakChance = Math.Clamp(settings.NetBreakChance, 0.0, 1.0);

            result.AppliedLineSnapChance = lineSnapChance;
            result.AppliedRodSnapChance = rodSnapChance;

            var totalWeight = 0.0;
            var totalGold = 0;
            var snapReplacementCost = 0.0;
            var minWeight = double.MaxValue;
            var maxWeight = 0.0;
            var heaviestFishName = string.Empty;

            for (int i = 0; i < iterations; i++)
            {
                if (StaticTools.NextDouble() < rodSnapChance)
                {
                    result.RodSnapCount++;
                    result.FailedAttempts++;
                    snapReplacementCost += ApplyRodSnapLosses(mockBoosts);
                    continue;
                }

                if (StaticTools.NextDouble() < lineSnapChance)
                {
                    result.LineSnapCount++;
                    result.FailedAttempts++;
                    snapReplacementCost += ApplyLineSnapLosses(mockBoosts);
                    continue;
                }

                if (StaticTools.NextDouble() < reelJamChance)
                {
                    result.FailedAttempts++;
                    snapReplacementCost += ApplySlotLoss(mockBoosts, EquipmentSlot.Reel);
                    continue;
                }

                if (StaticTools.NextDouble() < tackleBoxLostChance)
                {
                    result.FailedAttempts++;
                    snapReplacementCost += ApplySlotLoss(mockBoosts, EquipmentSlot.TackleBox);
                    continue;
                }

                if (StaticTools.NextDouble() < netBreakChance)
                {
                    result.FailedAttempts++;
                    snapReplacementCost += ApplySlotLoss(mockBoosts, EquipmentSlot.Net);
                    continue;
                }

                void Land()
                {
                    var fish = FishingCalculations.SelectRandomFish(fishTypes, simulationSettings, mockBoosts);
                    if (FishingCalculations.RollEvent(FishingCalculations.GetEventChance(settings.PredatorChance, mockBoosts, FishingBoostType.PredatorChance)) &&
                        FishingCalculations.TrySelectPredator(fishTypes, fish, simulationSettings, mockBoosts) is { } predator)
                    {
                        fish = predator;
                    }
                    var stars = FishingCalculations.CalculateStars(fish, mockBoosts);
                    var weight = FishingCalculations.CalculateWeight(fish, stars, mockBoosts);
                    var gold = FishingCalculations.CalculateGold(fish, stars, weight);

                    result.SuccessfulCatches++;
                    result.RarityCounts[fish.Rarity]++;

                    if (!result.FishCounts.ContainsKey(fish.Name))
                        result.FishCounts[fish.Name] = 0;
                    result.FishCounts[fish.Name]++;

                    result.StarCounts[stars]++;
                    totalWeight += weight;
                    totalGold += gold;

                    if (weight < minWeight)
                        minWeight = weight;

                    if (weight > maxWeight)
                    {
                        maxWeight = weight;
                        heaviestFishName = fish.Name;
                    }
                }

                Land();
                if (FishingCalculations.RollEvent(FishingCalculations.GetEventChance(settings.ExtraCatchChance, mockBoosts, FishingBoostType.ExtraCatchChance)))
                {
                    Land();
                }

                ConsumeUsesAfterCatch(mockBoosts);
            }

            result.AverageWeight = result.SuccessfulCatches > 0
                ? Math.Round(totalWeight / result.SuccessfulCatches, 2)
                : 0;
            result.AverageGold = Math.Round((double)totalGold / iterations, 2);
            result.TotalGold = totalGold;
            result.MinWeight = result.SuccessfulCatches > 0 ? Math.Round(minWeight, 2) : 0;
            result.MaxWeight = result.SuccessfulCatches > 0 ? Math.Round(maxWeight, 2) : 0;
            result.HeaviestFish = result.SuccessfulCatches > 0 ? heaviestFishName : "None";
            result.MostCommonFish = result.FishCounts.Any()
                ? result.FishCounts.OrderByDescending(kvp => kvp.Value).First().Key
                : "None";
            result.SnapFailureRatePercent = Math.Round((double)result.FailedAttempts / iterations * 100.0, 2);
            result.SnapReplacementCostTotal = Math.Round(snapReplacementCost, 2);
            result.NetGoldAfterSnapCosts = Math.Round(totalGold - snapReplacementCost, 2);
            result.NetAverageGoldPerAttempt = Math.Round(result.NetGoldAfterSnapCosts / iterations, 2);

            return result;
        }

        public async Task<Dictionary<Guid, FishProbability>> CalculateCatchProbabilities(List<Guid> shopItemIds)
        {
            var settings = await _fishingService.GetSettings();
            return await CalculateCatchProbabilities(settings?.BoostMode ?? false, settings?.BoostModeRarityMultiplier ?? 1.0, shopItemIds);
        }

        public async Task<Dictionary<Guid, FishProbability>> CalculateCatchProbabilities(bool useBoostMode, double boostModeMultiplier, List<Guid> shopItemIds)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var fishTypes = await context.FishTypes.AsNoTracking().Include(f => f.Categories).Where(f => f.Enabled).ToListAsync();
            if (!fishTypes.Any())
            {
                return new Dictionary<Guid, FishProbability>();
            }

            var shopItems = await context.FishingShopItems
                .AsNoTracking()
                .Include(s => s.TargetFishType)
                .Where(i => shopItemIds.Contains(i.Id))
                .ToListAsync();

            var mockBoosts = shopItems.Select(item => new UserFishingBoost
            {
                UserId = "calculation",
                ShopItemId = item.Id,
                ShopItem = item,
                IsEquipped = true,
                RemainingUses = 999
            }).ToList();

            return BuildFishProbabilityMap(fishTypes, useBoostMode, boostModeMultiplier, mockBoosts);
        }

        public async Task<RarityProbability> CalculateRarityProbabilities(bool useBoostMode, double boostModeMultiplier, List<Guid> shopItemIds)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var fishTypes = await context.FishTypes.AsNoTracking().Include(f => f.Categories).Where(f => f.Enabled).ToListAsync();
            if (!fishTypes.Any())
            {
                return new RarityProbability();
            }

            var shopItems = await context.FishingShopItems
                .AsNoTracking()
                .Include(s => s.TargetFishType)
                .Where(i => shopItemIds.Contains(i.Id))
                .ToListAsync();

            var mockBoosts = shopItems.Select(item => new UserFishingBoost
            {
                UserId = "calculation",
                ShopItemId = item.Id,
                ShopItem = item,
                IsEquipped = true,
                RemainingUses = 999
            }).ToList();

            var fishProbs = BuildFishProbabilityMap(fishTypes, useBoostMode, boostModeMultiplier, mockBoosts);

            var result = new RarityProbability();
            var rarityOrder = new[]
            {
                FishRarity.Common,
                FishRarity.Uncommon,
                FishRarity.Rare,
                FishRarity.Epic,
                FishRarity.Legendary,
                FishRarity.Mythical
            };

            foreach (var rarity in rarityOrder)
            {
                result.Probabilities[rarity] = 0.0;
            }

            var totalsByRarity = fishProbs.Values
                .GroupBy(fp => fp.Rarity)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.OverallChance));

            var presentRarities = rarityOrder.Where(r => totalsByRarity.GetValueOrDefault(r) > 0).ToList();
            if (presentRarities.Count == 0)
            {
                return result;
            }

            double runningTotal = 0;
            for (int i = 0; i < presentRarities.Count; i++)
            {
                var rarity = presentRarities[i];
                var rawPercent = totalsByRarity[rarity];

                if (i == presentRarities.Count - 1)
                {
                    var remainder = Math.Round(100.0 - runningTotal, 4);
                    result.Probabilities[rarity] = Math.Max(0, remainder);
                }
                else
                {
                    var rounded = Math.Round(rawPercent, 4);
                    result.Probabilities[rarity] = rounded;
                    runningTotal += rounded;
                }
            }

            return result;
        }

        public async Task<Dictionary<string, int>> CalculateRecommendedPricing(int targetWeeksForEndgame = 26)
        {
            var pricingSettings = await _habitsService.GetPricingSettings();
            return (await PlanPricing(pricingSettings with { TargetWeeks = targetWeeksForEndgame })).Prices;
        }

        public async Task<FishingPricingPlan> PlanPricing(FishingPricingSettings pricingSettings)
        {
            pricingSettings = pricingSettings.Normalize();
            var (habits, source) = await _habitsService.GetHabits(pricingSettings.HistoryDays);
            var bonusTimePercent = pricingSettings.BonusTimePercent ?? habits.BonusTimePercent ?? 0.0;

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var fishTypes = await context.FishTypes.AsNoTracking().Where(f => f.Enabled).ToListAsync();
            if (fishTypes.Count == 0)
            {
                return new FishingPricingPlan(pricingSettings, source, habits, bonusTimePercent, [], []);
            }

            var fishingSettings = await _fishingService.GetSettings() ?? new FishingSettings();
            var odds = FishingOdds.From(fishingSettings).Normalize();
            var goldPerCast = BuildGoldPerCast(fishTypes, odds, bonusTimePercent / 100.0, pricingSettings.BonusLuckMultiplier, fishingSettings.ExtraCatchChance, fishingSettings.PredatorChance);
            double NetGoldPerCast(IReadOnlyCollection<FishingShopItem> gear) => SpendableGold(goldPerCast(gear));

            var shopItems = await context.FishingShopItems.AsNoTracking().ToListAsync();

            Dictionary<string, List<(int Set, List<string> Items, double Weeks)>> TimelinePerGroup() =>
                FishingPlayerGroups.All.ToDictionary(x => x, x => FishingPricePlanner.Timeline(shopItems, habits.CastsPerWeek(x), NetGoldPerCast));

            var current = TimelinePerGroup();
            var prices = FishingPricePlanner.Plan(shopItems, pricingSettings.TargetWeeks, habits.CastsPerWeek(pricingSettings.PlayerGroup), NetGoldPerCast);
            var recommended = TimelinePerGroup();

            var sets = current[FishingPlayerGroups.Regular].Select((set, index) => new FishingSetPlan(
                set.Set,
                set.Items,
                FishingPlayerGroups.All
                    .Select(group => new FishingSetWeeks(group, Weeks(current[group][index].Weeks), Weeks(recommended[group][index].Weeks)))
                    .ToList())).ToList();

            return new FishingPricingPlan(pricingSettings, source, habits, bonusTimePercent, prices, sets);
        }

        public async Task<FishingWhatIf> TryOdds(FishingOdds? odds)
        {
            var pricingSettings = await _habitsService.GetPricingSettings();
            var (habits, _) = await _habitsService.GetHabits(pricingSettings.HistoryDays);
            var bonusShare = (pricingSettings.BonusTimePercent ?? habits.BonusTimePercent ?? 0) / 100.0;
            var fishingSettings = await _fishingService.GetSettings() ?? new FishingSettings();
            var current = FishingOdds.From(fishingSettings).Normalize();

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var fishTypes = await context.FishTypes.AsNoTracking().Where(f => f.Enabled).ToListAsync();
            if (fishTypes.Count == 0) return new FishingWhatIf(current, [], []);
            var shopItems = await context.FishingShopItems.AsNoTracking().ToListAsync();

            var currentGold = BuildGoldPerCast(fishTypes, current, bonusShare, pricingSettings.BonusLuckMultiplier, fishingSettings.ExtraCatchChance, fishingSettings.PredatorChance);
            var changedGold = BuildGoldPerCast(fishTypes, (odds ?? current).Normalize(), bonusShare, pricingSettings.BonusLuckMultiplier, fishingSettings.ExtraCatchChance, fishingSettings.PredatorChance);

            var setNumbers = FishingPricePlanner.Timeline(shopItems, 1, _ => 1).Select(x => x.Set).Prepend(0);
            var sets = setNumbers.Select(set =>
            {
                var gear = FishingPricePlanner.GearAfterSet(shopItems, set);
                return new FishingWhatIfSet(set, gear.Select(x => x.Name).ToList(), currentGold(gear).Net, changedGold(gear));
            }).ToList();

            double? WeeksToEverySet(string group, Func<IReadOnlyCollection<FishingShopItem>, FishingGoldPerCast> gold) =>
                Weeks(FishingPricePlanner.Timeline(shopItems, habits.CastsPerWeek(group), gear => SpendableGold(gold(gear))).LastOrDefault().Weeks);

            return new FishingWhatIf(current, sets, FishingPlayerGroups.All
                .Select(x => new FishingWhatIfWeeks(x, WeeksToEverySet(x, currentGold), WeeksToEverySet(x, changedGold)))
                .ToList());
        }

        // Gear that costs more to run than it earns would otherwise make the next set free.
        private static double SpendableGold(FishingGoldPerCast gold) => Math.Max(gold.Earned * 0.25, gold.Net);

        private static double? Weeks(double weeks) => double.IsFinite(weeks) ? Math.Round(weeks, 1) : null;

        #region Helper Calculation Methods

        private Func<IReadOnlyCollection<FishingShopItem>, FishingGoldPerCast> BuildGoldPerCast(
            List<FishType> fishTypes,
            FishingOdds odds,
            double bonusShare,
            double bonusLuckMultiplier,
            double extraCatchChance,
            double predatorChance)
        {
            return gear =>
            {
                double rarityBoost = 0, starBoost = 0, weightBoost = 0;
                foreach (var item in gear)
                {
                    AccumulateBoosts(item, ref rarityBoost, ref starBoost, ref weightBoost);
                }
                double LuckChance(double baseChance, FishingBoostType type) => Math.Clamp(
                    (double.IsFinite(baseChance) ? baseChance : 0) + gear.Sum(i => FishingValueRules.TotalBoost(i, type)), 0, 1);
                var catchesPerSuccess = 1 + LuckChance(extraCatchChance, FishingBoostType.ExtraCatchChance);
                var predator = LuckChance(predatorChance, FishingBoostType.PredatorChance);

                var normalGold = CalculateExpectedGoldWithBoosts(fishTypes, rarityBoost, starBoost, weightBoost, predatorChance: predator);
                var bonusGold = CalculateExpectedGoldWithBoosts(fishTypes, rarityBoost, starBoost, weightBoost, bonusLuckMultiplier, predator);
                return new FishingGoldPerCast(
                    (normalGold + ((bonusGold - normalGold) * bonusShare)) * odds.SuccessChance * catchesPerSuccess,
                    CalculateExpectedDurabilityUpkeep(gear, odds.RepairCostMultiplier),
                    CalculateExpectedAccidentSink(gear, odds.LineSnapChance, odds.RodSnapChance, odds.ReelJamChance, odds.TackleBoxLostChance, odds.NetBreakChance));
            };
        }
        private static void AccumulateBoosts(FishingShopItem item, ref double rarityBoost, ref double starBoost, ref double weightBoost)
        {
            ApplyBoostAmount(item.BoostType, item.BoostAmount, ref rarityBoost, ref starBoost, ref weightBoost);
            ApplyBoostAmount(item.BoostType2, item.BoostAmount2 ?? 0, ref rarityBoost, ref starBoost, ref weightBoost);
            ApplyBoostAmount(item.BoostType3, item.BoostAmount3 ?? 0, ref rarityBoost, ref starBoost, ref weightBoost);
        }

        private static void ApplyBoostAmount(FishingBoostType? boostType, double amount, ref double rarityBoost, ref double starBoost, ref double weightBoost)
        {
            if (boostType == null || amount <= 0) return;

            switch (boostType.Value)
            {
                case FishingBoostType.GeneralRarityBoost:
                    rarityBoost += amount;
                    break;
                case FishingBoostType.StarBoost:
                    starBoost += amount;
                    break;
                case FishingBoostType.WeightBoost:
                    weightBoost += amount;
                    break;
            }
        }

        private static double CalculateExpectedAccidentSink(
            IEnumerable<FishingShopItem> items,
            double lineSnapChance,
            double rodSnapChance,
            double reelJamChance,
            double tackleBoxLostChance,
            double netBreakChance)
        {
            var list = items.Where(i => !i.DisableBreaking).ToList();
            var rodCost = list.FirstOrDefault(i => i.EquipmentSlot == EquipmentSlot.Rod)?.Cost ?? 0;
            var lineCost = list.FirstOrDefault(i => i.EquipmentSlot == EquipmentSlot.Line)?.Cost ?? 0;
            var hookCost = list.FirstOrDefault(i => i.EquipmentSlot == EquipmentSlot.Hook)?.Cost ?? 0;
            var reelCost = list.FirstOrDefault(i => i.EquipmentSlot == EquipmentSlot.Reel)?.Cost ?? 0;
            var tackleCost = list.FirstOrDefault(i => i.EquipmentSlot == EquipmentSlot.TackleBox)?.Cost ?? 0;
            var netCost = list.FirstOrDefault(i => i.EquipmentSlot == EquipmentSlot.Net)?.Cost ?? 0;

            var baitLureCost = 0.0;
            foreach (var baitLure in list.Where(i => i.EquipmentSlot == EquipmentSlot.Bait || i.EquipmentSlot == EquipmentSlot.Lure))
            {
                if (baitLure.MaxUses.HasValue && baitLure.MaxUses.Value > 0)
                    baitLureCost += (double)baitLure.Cost / baitLure.MaxUses.Value;
                else
                    baitLureCost += baitLure.Cost;
            }

            var rodLoss = rodCost + lineCost + hookCost + baitLureCost;
            var lineLoss = lineCost + hookCost + baitLureCost;
            var reelLoss = reelCost;
            var tackleLoss = tackleCost;
            var netLoss = netCost;

            return (rodSnapChance * rodLoss)
                 + ((1.0 - rodSnapChance) * lineSnapChance * lineLoss)
                 + (reelJamChance * reelLoss)
                 + (tackleBoxLostChance * tackleLoss)
                 + (netBreakChance * netLoss);
        }

        private static double CalculateExpectedDurabilityUpkeep(
            IEnumerable<FishingShopItem> items,
            double repairCostMultiplier)
        {
            double totalUpkeep = 0.0;
            foreach (var item in items)
            {
                if (item.MaxDurability.HasValue && item.MaxDurability.Value > 0)
                {
                    var lossPerUse = Math.Max(0.0, item.DurabilityLossPerUse ?? 1.0);
                    var wearRatio = lossPerUse / item.MaxDurability.Value;
                    var effectiveMultiplier = repairCostMultiplier > 0 ? repairCostMultiplier : 1.0;
                    totalUpkeep += item.Cost * wearRatio * effectiveMultiplier;
                }
            }
            return totalUpkeep;
        }

        private double CalculateExpectedGoldWithBoosts(
            List<FishType> fishTypes,
            double rarityBoost,
            double starBoost,
            double weightBoost,
            double globalRarityMultiplier = 1.0,
            double predatorChance = 0)
        {
            var rarityWeights = FishingRarityWeightProfiles.CreateAvailableWeights(fishTypes);

            if (globalRarityMultiplier > 1.0)
            {
                FishingRarityWeightProfiles.ApplyGlobalRarityMultiplier(rarityWeights, globalRarityMultiplier);
            }

            if (rarityBoost > 0)
            {
                FishingRarityWeightProfiles.ApplyProgressiveGeneralRarityBoost(rarityWeights, rarityBoost);
            }

            var totalRarityWeight = rarityWeights.Values.Sum();
            if (totalRarityWeight <= 0) return 0.0;

            var starProbabilities = BuildStarProbabilities(starBoost);
            var weightMultiplier = 1.0 + weightBoost;
            double FishGold(FishType fish) => starProbabilities.Sum(s => s.Value * ExpectedCatchGold(fish, s.Key, weightMultiplier));

            // Fish in a rarity split its weight evenly, matching how a cast picks one.
            Dictionary<FishType, double> Odds(IEnumerable<FishType> pool)
            {
                var byRarity = pool.Where(f => rarityWeights.GetValueOrDefault(f.Rarity) > 0).GroupBy(f => f.Rarity).ToList();
                var total = byRarity.Sum(g => rarityWeights[g.Key]);
                return total <= 0
                    ? []
                    : byRarity.SelectMany(g => g.Select(f => (f, rarityWeights[g.Key] / total / g.Count()))).ToDictionary(x => x.f, x => x.Item2);
            }

            double expectedGold = 0.0;
            foreach (var (fish, probability) in Odds(fishTypes))
            {
                var hookedGold = FishGold(fish);
                var predators = predatorChance > 0 ? Odds(FishingCalculations.PredatorCandidates(fishTypes, fish)) : [];
                expectedGold += probability * (predators.Count == 0
                    ? hookedGold
                    : (1 - predatorChance) * hookedGold + predatorChance * predators.Sum(p => p.Value * FishGold(p.Key)));
            }

            return expectedGold;
        }

        private static double ExpectedCatchGold(FishType fish, int stars, double weightMultiplier)
        {
            var avgWeightMultiplier = (0.8 + 1.13) / 2.0;
            var starWeightMultiplier = stars switch { 3 => 1.5, 2 => 1.2, _ => 1.0 };
            var expectedWeight = fish.BaseWeight * avgWeightMultiplier * starWeightMultiplier * weightMultiplier;

            var (minGoldMultiplier, maxGoldMultiplier) = stars switch
            {
                3 => (1.25, 1.41),
                2 => (1.0, 1.25),
                _ => (0.75, 1.0)
            };

            var avgGoldMultiplier = (minGoldMultiplier + maxGoldMultiplier) / 2.0;
            var weightGoldMultiplier = 1.0;
            if (fish.BaseWeight > 0)
            {
                var weightRatio = expectedWeight / fish.BaseWeight;
                weightGoldMultiplier = 0.9 + ((weightRatio - 0.8) / (1.13 - 0.8) * 0.165);
                weightGoldMultiplier = Math.Max(0.9, Math.Min(1.065, weightGoldMultiplier));
            }

            return Math.Max(1, fish.BaseGold * avgGoldMultiplier * weightGoldMultiplier);
        }

        private static Dictionary<int, double> BuildStarProbabilities(double totalStarBoost)
        {
            var threeStarThreshold = 5.0 + (totalStarBoost * 100.0);
            var twoStarThreshold = 20.0 + (totalStarBoost * 100.0);

            var p3 = Math.Clamp(threeStarThreshold, 0.0, 100.0) / 100.0;
            var p3OrP2 = Math.Clamp(threeStarThreshold + twoStarThreshold, 0.0, 100.0) / 100.0;
            var p2 = Math.Max(0.0, p3OrP2 - p3);
            var p1 = Math.Max(0.0, 1.0 - p3 - p2);

            return new Dictionary<int, double>
            {
                { 1, p1 },
                { 2, p2 },
                { 3, p3 }
            };
        }

        private Dictionary<Guid, FishProbability> BuildFishProbabilityMap(
            List<FishType> fishTypes,
            bool useBoostMode,
            double boostModeMultiplier,
            List<UserFishingBoost> boosts)
        {
            var settings = new FishingSettings
            {
                BoostMode = useBoostMode,
                BoostModeRarityMultiplier = boostModeMultiplier
            };

            var overallByFish = ComputeExactOverallProbabilities(fishTypes, settings, boosts);
            var rarityTotalChance = fishTypes
                .GroupBy(f => f.Rarity)
                .ToDictionary(g => g.Key, g => g.Sum(f => overallByFish.GetValueOrDefault(f.Id, 0.0)));

            var probabilities = new Dictionary<Guid, FishProbability>(fishTypes.Count);
            foreach (var fish in fishTypes)
            {
                var overallChance = overallByFish.GetValueOrDefault(fish.Id, 0.0);
                var rarityChance = rarityTotalChance.GetValueOrDefault(fish.Rarity, 0.0);
                var withinRarityChance = rarityChance > 0 ? overallChance / rarityChance : 0.0;

                probabilities[fish.Id] = new FishProbability
                {
                    FishId = fish.Id,
                    FishName = fish.Name,
                    Rarity = fish.Rarity,
                    RarityChance = Math.Round(rarityChance * 100, 4),
                    WithinRarityChance = Math.Round(withinRarityChance * 100, 4),
                    OverallChance = Math.Round(overallChance * 100, 4),
                    ExpectedAttemptsForOneCatch = overallChance > 0 ? (int)Math.Ceiling(1.0 / overallChance) : 0
                };
            }

            return probabilities;
        }

        private static Dictionary<Guid, double> ComputeExactOverallProbabilities(
            List<FishType> fishTypes,
            FishingSettings settings,
            List<UserFishingBoost> boosts)
        {
            var result = fishTypes.ToDictionary(f => f.Id, _ => 0.0);
            if (fishTypes.Count == 0) return result;

            // Compute category attraction branches matching FishingCalculations.SelectRandomFishWithDetails
            var categoryBranches = boosts
                .Where(b => b.ShopItem != null && !string.IsNullOrWhiteSpace(b.ShopItem.TargetCategory))
                .Select(b =>
                {
                    var item = b.ShopItem!;
                    var amt = (item.BoostType == FishingBoostType.SpecificCategoryBoost ? item.BoostAmount : 0) +
                              (item.BoostType2 == FishingBoostType.SpecificCategoryBoost ? item.BoostAmount2 ?? 0 : 0) +
                              (item.BoostType3 == FishingBoostType.SpecificCategoryBoost ? item.BoostAmount3 ?? 0 : 0);
                    return (Category: item.TargetCategory!.Trim(), Amount: amt);
                })
                .Where(x => x.Amount > 0)
                .GroupBy(x => x.Category, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Category: g.Key, RawTotal: g.Sum(x => x.Amount)))
                .OrderByDescending(x => x.RawTotal)
                .ToList();

            var remainingProb = 1.0;
            foreach (var (category, rawTotal) in categoryBranches)
            {
                var matching = fishTypes
                    .Where(f => f.Categories.Any(c => c.Category.Equals(category, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (matching.Count == 0) continue;

                var chance = Math.Clamp(rawTotal, 0.0, 0.85);
                var branchProb = remainingProb * chance;
                remainingProb -= branchProb;
                AccumulatePoolProbabilities(result, matching, settings, boosts, branchProb);
            }

            if (remainingProb > 0)
            {
                AccumulatePoolProbabilities(result, fishTypes, settings, boosts, remainingProb);
            }

            return result;
        }

        private static void AccumulatePoolProbabilities(
            Dictionary<Guid, double> target,
            List<FishType> pool,
            FishingSettings settings,
            List<UserFishingBoost> boosts,
            double branchWeight)
        {
            var weights = FishingCalculations.ComputeEffectiveFishWeights(pool, settings, boosts);
            var total = weights.Sum(w => w.Weight);
            if (total <= 0) return;

            var baseProbs = weights.Select(w => (w.Fish, Prob: w.Weight / total)).ToList();

            // Account for consumable GeneralRarityBoost advantage roll matching FishingCalculations.SelectRandomFishWithDetails
            var consumableRarityBoost = boosts
                .Where(b => b.ShopItem?.MaxUses.HasValue == true)
                .Sum(b =>
                    (b.ShopItem!.BoostType == FishingBoostType.GeneralRarityBoost ? b.ShopItem.BoostAmount : 0) +
                    (b.ShopItem.BoostType2 == FishingBoostType.GeneralRarityBoost ? b.ShopItem.BoostAmount2 ?? 0 : 0) +
                    (b.ShopItem.BoostType3 == FishingBoostType.GeneralRarityBoost ? b.ShopItem.BoostAmount3 ?? 0 : 0));

            var advantageChance = consumableRarityBoost >= 0.25 ? Math.Min(0.75, consumableRarityBoost) : 0.0;
            if (advantageChance <= 0)
            {
                foreach (var (fish, prob) in baseProbs)
                {
                    if (target.ContainsKey(fish.Id))
                    {
                        target[fish.Id] += branchWeight * prob;
                    }
                }
                return;
            }

            for (int i = 0; i < baseProbs.Count; i++)
            {
                var (fish, p) = baseProbs[i];
                double strictlyBetter = 0.0;
                double strictlyWorse = 0.0;
                for (int j = 0; j < baseProbs.Count; j++)
                {
                    var other = baseProbs[j].Fish;
                    if (other.Rarity > fish.Rarity || (other.Rarity == fish.Rarity && other.BaseGold > fish.BaseGold))
                    {
                        strictlyBetter += baseProbs[j].Prob;
                    }
                    else if (fish.Rarity > other.Rarity || (fish.Rarity == other.Rarity && fish.BaseGold > other.BaseGold))
                    {
                        strictlyWorse += baseProbs[j].Prob;
                    }
                }

                var finalProb = (1.0 - advantageChance) * p + advantageChance * p * (1.0 - strictlyBetter + strictlyWorse);
                if (target.ContainsKey(fish.Id))
                {
                    target[fish.Id] += branchWeight * finalProb;
                }
            }
        }

        private static double ApplySlotLoss(List<UserFishingBoost> boosts, EquipmentSlot slot)
        {
            var item = boosts.FirstOrDefault(b => b.ShopItem?.EquipmentSlot == slot);
            if (item?.ShopItem != null && !item.ShopItem.DisableBreaking)
            {
                return item.ShopItem.Cost;
            }
            return 0.0;
        }

        private static double ApplyLineSnapLosses(List<UserFishingBoost> boosts)
        {
            var replacementCost = 0.0;
            foreach (var item in boosts.Where(b => (b.ShopItem?.EquipmentSlot == EquipmentSlot.Line || b.ShopItem?.EquipmentSlot == EquipmentSlot.Hook) && b.ShopItem?.DisableBreaking != true))
            {
                replacementCost += item.ShopItem?.Cost ?? 0;
            }

            var baitLureItems = boosts
                .Where(b => (b.ShopItem?.EquipmentSlot == EquipmentSlot.Bait || b.ShopItem?.EquipmentSlot == EquipmentSlot.Lure) && b.ShopItem?.DisableBreaking != true)
                .ToList();

            foreach (var item in baitLureItems)
            {
                if (item.RemainingUses == -1)
                {
                    replacementCost += item.ShopItem?.Cost ?? 0;
                }
                else if (item.RemainingUses > 0)
                {
                    var maxUses = item.ShopItem?.MaxUses ?? 1;
                    var perUseCost = maxUses > 0 ? (item.ShopItem?.Cost ?? 0) / (double)maxUses : item.ShopItem?.Cost ?? 0;
                    replacementCost += perUseCost;
                }
            }

            return replacementCost;
        }

        private static double ApplyRodSnapLosses(List<UserFishingBoost> boosts)
        {
            var replacementCost = 0.0;
            foreach (var rod in boosts.Where(b => b.ShopItem?.EquipmentSlot == EquipmentSlot.Rod && b.ShopItem?.DisableBreaking != true))
            {
                replacementCost += rod.ShopItem?.Cost ?? 0;
            }

            replacementCost += ApplyLineSnapLosses(boosts);
            return replacementCost;
        }

        private static void ConsumeUsesAfterCatch(List<UserFishingBoost> boosts)
        {
            var removable = new List<UserFishingBoost>();

            foreach (var boost in boosts)
            {
                if (boost.RemainingUses == -1) continue;

                if (boost.RemainingUses > 0)
                {
                    boost.RemainingUses--;
                }

                if (boost.RemainingUses <= 0)
                {
                    removable.Add(boost);
                }
            }

            foreach (var expired in removable)
            {
                boosts.Remove(expired);
            }
        }
        #endregion
    }
}
