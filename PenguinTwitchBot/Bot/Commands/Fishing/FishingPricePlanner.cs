using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    /// <summary>
    /// Prices permanent gear so that buying every stage, one full set after another, finishes at the target week.
    /// </summary>
    public static class FishingPricePlanner
    {
        private const int MinimumPrice = 10;
        private static readonly double[] StageEnds = [2 / 26.0, 6 / 26.0, 12 / 26.0, 1.0];

        public static bool IsPriced(FishingShopItem item) =>
            item.Enabled &&
            !item.IsAdminOnly &&
            !item.IsConsumable &&
            !item.MaxUses.HasValue &&
            item.EquipmentSlot is EquipmentSlot.Rod or EquipmentSlot.Reel or EquipmentSlot.Line
                or EquipmentSlot.Hook or EquipmentSlot.TackleBox or EquipmentSlot.Net;

        /// <param name="items">Detached shop items. Their costs are overwritten with the planned prices.</param>
        /// <param name="netGoldPerCast">Net gold per cast for a player wearing the given gear at its planned price.</param>
        public static Dictionary<string, int> Plan(
            IEnumerable<FishingShopItem> items,
            double targetWeeks,
            double castsPerWeek,
            Func<IReadOnlyCollection<FishingShopItem>, double> netGoldPerCast)
        {
            var stages = AssignStages(items.Where(IsPriced));
            var owned = new Dictionary<EquipmentSlot, FishingShopItem>();
            var prices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (stages.Count == 0) return prices;

            // A set that covers few slots gets less time, so a lone item isn't priced like a full set.
            var shares = Enumerable.Range(0, StageEnds.Length)
                .Select(stage => (StageEnds[stage] - (stage == 0 ? 0 : StageEnds[stage - 1]))
                    * stages.Where(x => x.Stage == stage).Select(x => x.Item.EquipmentSlot).Distinct().Count())
                .ToList();
            var totalWeeks = targetWeeks * StageEnds[stages.Max(x => x.Stage)];

            for (var stage = 0; stage < StageEnds.Length; stage++)
            {
                var slots = stages.Where(x => x.Stage == stage).GroupBy(x => x.Item.EquipmentSlot!.Value).ToList();
                if (slots.Count == 0) continue;

                var budget = shares[stage] / shares.Sum() * totalWeeks * castsPerWeek * netGoldPerCast(owned.Values);

                // A player buys one item per slot, so alternatives in the same slot share that slot's part of the budget.
                var totalWeight = slots.Sum(slot => slot.Average(x => x.Weight));
                foreach (var slot in slots)
                {
                    var floor = owned.TryGetValue(slot.Key, out var current) ? current.Cost + 1 : MinimumPrice;
                    foreach (var (item, _, weight) in slot.OrderBy(x => x.Weight))
                    {
                        item.Cost = (int)Math.Clamp(Math.Round(budget * weight / totalWeight), floor, int.MaxValue);
                        prices[item.Name] = item.Cost;
                        owned[slot.Key] = item;
                    }
                }
            }

            return prices;
        }

        /// <summary>How many weeks after starting from zero each set is complete, at the items' current costs.</summary>
        public static List<(int Set, List<string> Items, double Weeks)> Timeline(
            IEnumerable<FishingShopItem> items,
            double castsPerWeek,
            Func<IReadOnlyCollection<FishingShopItem>, double> netGoldPerCast)
        {
            var owned = new Dictionary<EquipmentSlot, FishingShopItem>();
            var timeline = new List<(int, List<string>, double)>();
            var weeks = 0.0;

            foreach (var stage in AssignStages(items.Where(IsPriced)).GroupBy(x => x.Stage).OrderBy(x => x.Key))
            {
                var slots = stage.GroupBy(x => x.Item.EquipmentSlot!.Value).ToList();
                weeks += slots.Sum(slot => slot.Average(x => x.Item.Cost)) / (castsPerWeek * netGoldPerCast(owned.Values));
                foreach (var slot in slots)
                {
                    owned[slot.Key] = slot.MaxBy(x => x.Weight).Item;
                }

                timeline.Add((stage.Key + 1, stage.OrderBy(x => x.Item.EquipmentSlot).Select(x => x.Item.Name).ToList(), weeks));
            }

            return timeline;
        }

        /// <summary>The best item per slot for a player who has completed every set up to and including this one.</summary>
        public static List<FishingShopItem> GearAfterSet(IEnumerable<FishingShopItem> items, int set) =>
            AssignStages(items.Where(IsPriced))
                .Where(x => x.Stage < set)
                .GroupBy(x => x.Item.EquipmentSlot)
                .OrderBy(x => x.Key)
                .Select(x => x.MaxBy(i => i.Weight).Item)
                .ToList();

        private static List<(FishingShopItem Item, int Stage, double Weight)> AssignStages(IEnumerable<FishingShopItem> items) =>
            items
                .GroupBy(x => x.EquipmentSlot!.Value)
                .SelectMany(slot =>
                {
                    var ordered = slot.OrderBy(x => x.Cost).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
                    return ordered.Select((item, index) => (
                        item,
                        ordered.Count == 1 ? 0 : (int)Math.Round(index * (StageEnds.Length - 1) / (double)(ordered.Count - 1)),
                        (double)Math.Max(1, item.Cost)));
                })
                .ToList();
    }
}
