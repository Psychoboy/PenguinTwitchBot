using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public partial class FishingAnalyticsService
    {
        private const double TightShare = 0.25;

        public async Task<FishingCheckup> GetCheckup()
        {
            var pricingSettings = await _habitsService.GetPricingSettings();
            var settings = await _fishingService.GetSettings() ?? new FishingSettings();
            var now = DateTime.UtcNow;
            var from = now.AddDays(-pricingSettings.HistoryDays);

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var catches = await context.FishCatches.AsNoTracking()
                .Select(x => new { x.UserId, x.FishTypeId, x.Weight, x.GoldEarned, x.CaughtAt, x.IsExtraCatch, x.EatenFishTypeId })
                .ToListAsync();
            var snaps = await context.FishingSnapEvents.AsNoTracking()
                .Where(x => x.SnappedAt >= from)
                .Select(x => new { x.UserId, x.SnapType, x.TotalGoldLost, x.SnappedAt })
                .ToListAsync();
            var boardWeeks = FishingBoardActivity.Calculate(catches.Select(x => (x.UserId, x.FishTypeId, x.Weight, x.GoldEarned, x.CaughtAt)), now);
            var boards = FishingBoardActivity.Evaluate(boardWeeks);

            var recentCatches = catches.Where(x => x.CaughtAt >= from).ToList();
            var recorded = recentCatches.Where(x => x.IsExtraCatch.HasValue).ToList();
            var doubleCatches = recorded.Count(x => x.IsExtraCatch == true);
            var luckyCasts = new FishingLuckyCasts(
                recorded.Count - doubleCatches,
                doubleCatches,
                recorded.Count(x => x.EatenFishTypeId.HasValue),
                settings.ExtraCatchChance,
                settings.PredatorChance);
            var activity = FishingActivity.Create(
                recentCatches.Select(x => (x.UserId, x.CaughtAt)).Concat(snaps.Select(x => (x.UserId, x.SnappedAt))), now);
            if (activity == null)
            {
                var unknown = FishingCheckupAnswer.Create(FishingCheckupStatus.Unknown, $"Nobody has fished in the last {pricingSettings.HistoryDays} days.");
                return new FishingCheckup(pricingSettings.HistoryDays, 0, 0, unknown, [], unknown, [], boards, boardWeeks, luckyCasts);
            }

            var firstCast = activity.From;
            var repairs = await context.FishingRepairEvents.AsNoTracking()
                .Where(x => x.RepairedAt >= firstCast)
                .Select(x => new { x.UserId, x.GoldPaid })
                .ToListAsync();
            var balances = (await context.FishingGolds.AsNoTracking().Select(x => new { x.UserId, x.TotalGold }).ToListAsync())
                .GroupBy(x => x.UserId)
                .ToDictionary(x => x.Key, x => x.Sum(g => (long)g.TotalGold));
            var gearByUser = (await context.UserFishingBoosts.AsNoTracking().Include(x => x.ShopItem).Where(x => x.ShopItem != null).ToListAsync())
                .GroupBy(x => x.UserId)
                .ToDictionary(x => x.Key, x => BestPerSlot(x.Select(b => b.ShopItem!)));
            var shopItems = await context.FishingShopItems.AsNoTracking().ToListAsync();
            var fishTypes = await context.FishTypes.AsNoTracking().Where(x => x.Enabled).ToListAsync();

            var earnedByUser = recentCatches.GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.Sum(c => (double)c.GoldEarned));
            var lostByUser = snaps.GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.Sum(s => (double)s.TotalGoldLost));
            var repairsByUser = repairs.GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.Sum(r => (double)r.GoldPaid));

            List<FishingShopItem> Gear(string userId) => gearByUser.GetValueOrDefault(userId) ?? [];

            // With repairs off, worn-out gear has to be bought again and nothing records that cost.
            double WearCost(FishingPlayerActivity player) => settings.RepairCostMultiplier > 0
                ? repairsByUser.GetValueOrDefault(player.UserId)
                : CalculateExpectedDurabilityUpkeep(Gear(player.UserId), 0) * player.Casts;

            var goldByGroup = activity.Groups.Select(group =>
            {
                var streams = (double)group.Players.Sum(x => x.Streams);
                var earned = group.Players.Sum(x => earnedByUser.GetValueOrDefault(x.UserId)) / streams;
                var wear = group.Players.Sum(WearCost) / streams;
                var accidents = group.Players.Sum(x => lostByUser.GetValueOrDefault(x.UserId)) / streams;
                return new FishingGroupGold(group.Name, group.Players.Count, earned, wear, accidents, earned - wear - accidents);
            }).ToList();
            var costliestAccident = snaps.GroupBy(x => x.SnapType).MaxBy(x => x.Sum(s => s.TotalGoldLost))?.Key;

            var bonusShare = (pricingSettings.BonusTimePercent ?? (await _habitsService.GetHabits(pricingSettings.HistoryDays)).Habits.BonusTimePercent ?? 0) / 100.0;
            var goldPerCast = BuildGoldPerCast(fishTypes, FishingOdds.From(settings).Normalize(), bonusShare, pricingSettings.BonusLuckMultiplier, settings.ExtraCatchChance, settings.PredatorChance);
            var forSale = shopItems.Where(FishingPricePlanner.IsPriced).ToList();

            var upgradesByGroup = activity.Groups.Select(group =>
            {
                var waits = group.Players.Select(player =>
                {
                    var gear = Gear(player.UserId);
                    var next = forSale
                        .Where(x => x.Cost > (gear.FirstOrDefault(g => g.EquipmentSlot == x.EquipmentSlot)?.Cost ?? -1))
                        .MinBy(x => x.Cost);
                    if (next == null) return (double?)null;

                    var missing = next.Cost - balances.GetValueOrDefault(player.UserId);
                    if (missing <= 0) return 0;
                    var net = fishTypes.Count == 0 ? 0 : goldPerCast(gear).Net;
                    return net > 0 ? missing / (net * player.Casts / activity.Weeks) : double.PositiveInfinity;
                }).ToList();

                var saving = waits.Where(x => x > 0 && double.IsFinite(x.Value)).Select(x => x!.Value).ToList();
                return new FishingGroupUpgrade(
                    group.Name,
                    group.Players.Count,
                    waits.Count(x => x == 0),
                    saving.Count,
                    waits.Count(x => x == double.PositiveInfinity),
                    waits.Count(x => x == null),
                    saving.Count > 0 ? Math.Round(FishingActivity.Median(saving), 1) : null);
            }).ToList();

            return new FishingCheckup(
                pricingSettings.HistoryDays,
                activity.Streams,
                activity.PlayerCount,
                EvaluateGold(goldByGroup, settings, costliestAccident),
                goldByGroup,
                EvaluateUpgrades(upgradesByGroup, forSale.Count, pricingSettings),
                upgradesByGroup,
                boards,
                boardWeeks,
                luckyCasts);
        }

        public static FishingCheckupAnswer EvaluateGold(IReadOnlyCollection<FishingGroupGold> groups, FishingSettings settings, string? costliestAccident)
        {
            var worst = groups.MinBy(x => x.EarnedPerStream > 0 ? x.NetPerStream / x.EarnedPerStream : double.NegativeInfinity)!;
            var losing = groups.Where(x => x.NetPerStream <= 0).Select(x => x.Group.ToLowerInvariant()).ToList();
            if (losing.Count == 0 && worst.NetPerStream >= worst.EarnedPerStream * TightShare)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Good, "Gaining. Every group keeps a good part of what it earns.");
            }

            var suggestion = worst.AccidentsPerStream > worst.RepairsPerStream
                ? $"Lower the {AccidentName(costliestAccident)} chance in the fishing settings. It costs your players the most gold."
                : settings.RepairCostMultiplier > 0
                    ? $"Lower the Repair Cost Multiplier in the fishing settings. It's {settings.RepairCostMultiplier:0.##} now."
                    : "Set the Repair Cost Multiplier in the fishing settings to about 0.25. Repairs are off now, so worn-out gear has to be bought again.";

            return losing.Count > 0
                ? FishingCheckupAnswer.Create(FishingCheckupStatus.Problem, $"Losing, for {string.Join(" and ", losing)} players. Repairs and accidents cost them as much as they earn, or more.", suggestion)
                : FishingCheckupAnswer.Create(FishingCheckupStatus.Watch, $"Gaining, but {worst.Group.ToLowerInvariant()} players keep only {worst.NetPerStream / worst.EarnedPerStream * 100:0}% of what they earn.", suggestion);
        }

        public static FishingCheckupAnswer EvaluateUpgrades(IReadOnlyCollection<FishingGroupUpgrade> groups, int itemsForSale, FishingPricingSettings settings)
        {
            if (itemsForSale == 0)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Unknown, "Your shop has no permanent gear to save for.", "Add shop items, or use Generate Default Items.");
            }

            var target = groups.First(x => x.Group == settings.PlayerGroup);
            var name = target.Group.ToLowerInvariant();
            const string pricing = "Calculate new prices under Dynamic Pricing";

            if (target.CannotEarn * 2 > target.Players)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Problem, $"Never, for most {name} players. Their gear costs more to run than it earns.", "Lower the accident chances or the Repair Cost Multiplier in the fishing settings.");
            }

            if (target.OwnsEverything * 2 > target.Players)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Watch, $"Most {name} players already own the best gear, so they have nothing to save for.", $"Add better items to the shop. For your next season, {char.ToLowerInvariant(pricing[0])}{pricing[1..]} with more weeks.");
            }

            if ((target.CanBuyNow + target.OwnsEverything) * 2 > target.Players)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Watch, $"Most {name} players can already afford their next upgrade.", $"{pricing} with more weeks.");
            }

            if (target.WeeksToNext is not { } weeks)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Good, $"{target.Group} players are spread between buying, saving and owning everything.");
            }

            // One whole set is a quarter of the target, so a single item shouldn't take that long.
            var answer = $"About {weeks:0.#} weeks for {name} players who are saving.";
            return weeks > settings.TargetWeeks / 4.0
                ? FishingCheckupAnswer.Create(FishingCheckupStatus.Problem, $"{answer} That's slow for your target of {settings.TargetWeeks} weeks for every set.", $"{pricing}.")
                : FishingCheckupAnswer.Create(FishingCheckupStatus.Good, answer);
        }

        private static string AccidentName(string? snapType) => snapType switch
        {
            "Rod" => "rod snap",
            "Reel" => "reel jam",
            "TackleBox" => "tackle box loss",
            "Net" => "net break",
            _ => "line snap"
        };

        private static List<FishingShopItem> BestPerSlot(IEnumerable<FishingShopItem> items) =>
            items.Where(x => x.EquipmentSlot.HasValue && !x.IsConsumable && !x.MaxUses.HasValue)
                .GroupBy(x => x.EquipmentSlot)
                .Select(x => x.MaxBy(i => i.Cost)!)
                .ToList();
    }
}
