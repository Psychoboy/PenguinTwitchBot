using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public class FishingPricePlannerTests
    {
        private static FishingShopItem Item(string name, EquipmentSlot slot, int cost) =>
            new() { Name = name, EquipmentSlot = slot, Cost = cost, Enabled = true };

        private static List<FishingShopItem> FourStageShop() =>
            new[] { EquipmentSlot.Rod, EquipmentSlot.Reel, EquipmentSlot.Line, EquipmentSlot.Hook }
                .SelectMany(slot => new[] { 150, 400, 1000, 2500 }.Select((cost, i) => Item($"{slot}{i}", slot, cost)))
                .ToList();

        [Fact]
        public void Plan_AllSetsTogetherCostWhatIsEarnedByTheTargetWeek()
        {
            var prices = FishingPricePlanner.Plan(FourStageShop(), targetWeeks: 26, castsPerWeek: 100, _ => 10);

            Assert.Equal(26 * 100 * 10, prices.Values.Sum());
            Assert.Equal(2 * 100 * 10, prices.Where(x => x.Key.EndsWith('0')).Sum(x => x.Value));
        }

        [Fact]
        public void GearAfterSet_UsesWhateverTheShopSells()
        {
            var shop = FourStageShop();
            shop.Add(Item("Only Net", EquipmentSlot.Net, 300));

            Assert.Empty(FishingPricePlanner.GearAfterSet(shop, 0));
            Assert.Equal(["Hook1", "Line1", "Only Net", "Reel1", "Rod1"], FishingPricePlanner.GearAfterSet(shop, 2).Select(x => x.Name).Order());
        }

        [Fact]
        public void Plan_LoneMiddleItemIsNotPricedLikeAFullSet()
        {
            var shop = new[] { EquipmentSlot.Rod, EquipmentSlot.Reel, EquipmentSlot.Line, EquipmentSlot.Hook }
                .SelectMany(slot => new[] { Item($"{slot}Starter", slot, 150), Item($"{slot}Best", slot, 2500) })
                .Append(Item("Middle Rod", EquipmentSlot.Rod, 400))
                .ToList();

            var prices = FishingPricePlanner.Plan(shop, targetWeeks: 26, castsPerWeek: 100, _ => 10);

            Assert.Equal(26 * 100 * 10, prices.Values.Sum(), 10.0);
            Assert.True(prices["Middle Rod"] < prices["RodBest"]);
            Assert.Equal(prices["ReelBest"], prices["RodBest"]);
        }

        [Fact]
        public void Plan_SingleItemPerSlotIsStarterGear()
        {
            var prices = FishingPricePlanner.Plan([Item("Only Rod", EquipmentSlot.Rod, 100)], 26, 100, _ => 10);

            Assert.Equal(2000, prices["Only Rod"]);
        }

        [Fact]
        public void Plan_SkipsDisabledAdminAndConsumableItems()
        {
            var disabled = Item("Disabled", EquipmentSlot.Rod, 100);
            disabled.Enabled = false;
            var admin = Item("Admin", EquipmentSlot.Rod, 100);
            admin.IsAdminOnly = true;
            var limited = Item("Limited", EquipmentSlot.Rod, 100);
            limited.MaxUses = 5;

            Assert.Empty(FishingPricePlanner.Plan([disabled, admin, limited], 26, 100, _ => 10));
        }

        [Fact]
        public void Plan_LaterGearAlwaysCostsMoreWithinASlot()
        {
            var prices = FishingPricePlanner.Plan(FourStageShop(), 1, 1, _ => 0.01);

            Assert.True(prices["Rod0"] < prices["Rod1"]);
            Assert.True(prices["Rod1"] < prices["Rod2"]);
            Assert.True(prices["Rod2"] < prices["Rod3"]);
        }
    }
}
