using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing;

public class FishingBonusEventsTests
{
    private static FishType Fish(string name, FishRarity rarity, double weight, string? personUserId = null) =>
        new() { Id = Guid.CreateVersion7(), Name = name, Rarity = rarity, BaseWeight = weight, BaseGold = 10, Enabled = true, PersonUserId = personUserId };

    private static UserFishingBoost Gear(FishingBoostType type, double amount, double? durability = null) =>
        new() { Id = Guid.CreateVersion7(), CurrentDurability = durability, ShopItem = new FishingShopItem { Name = type.ToString(), BoostType = type, BoostAmount = amount } };

    [Fact]
    public void EventChance_AddsGearToTheSettingAndClamps()
    {
        Assert.Equal(0.04, FishingCalculations.GetEventChance(0.01, [Gear(FishingBoostType.ExtraCatchChance, 0.03)], FishingBoostType.ExtraCatchChance), 6);
        Assert.Equal(0.01, FishingCalculations.GetEventChance(0.01, [Gear(FishingBoostType.PredatorChance, 0.03)], FishingBoostType.ExtraCatchChance), 6);
        Assert.Equal(1, FishingCalculations.GetEventChance(0.9, [Gear(FishingBoostType.ExtraCatchChance, 0.5)], FishingBoostType.ExtraCatchChance));
        Assert.Equal(0, FishingCalculations.GetEventChance(double.NaN, [], FishingBoostType.ExtraCatchChance));
    }

    [Fact]
    public void EventChance_IgnoresBrokenGear()
    {
        Assert.Equal(0.01, FishingCalculations.GetEventChance(0.01, [Gear(FishingBoostType.ExtraCatchChance, 0.5, durability: 0)], FishingBoostType.ExtraCatchChance), 6);
    }

    [Fact]
    public void RollEvent_RespectsTheEdges()
    {
        Assert.False(FishingCalculations.RollEvent(0));
        Assert.True(FishingCalculations.RollEvent(1));
    }

    [Fact]
    public void Predator_IsHeavierAndAtMostOneRarityHigherAndNeverAPerson()
    {
        var hooked = Fish("Minnow", FishRarity.Common, 1);
        var heavierCommon = Fish("Bass", FishRarity.Common, 3);
        var heavierUncommon = Fish("Pike", FishRarity.Uncommon, 6);
        var tooRare = Fish("Shark", FishRarity.Rare, 50);
        var lighter = Fish("Shrimp", FishRarity.Common, 0.2);
        var person = Fish("Mod", FishRarity.Common, 80, personUserId: "42");
        var pool = new List<FishType> { hooked, heavierCommon, heavierUncommon, tooRare, lighter, person };

        for (var i = 0; i < 200; i++)
        {
            var predator = FishingCalculations.TrySelectPredator(pool, hooked, null, []);
            Assert.NotNull(predator);
            Assert.Contains(predator, new[] { heavierCommon, heavierUncommon });
        }
    }

    [Fact]
    public void Predator_IsNullWhenNothingBiggerFits()
    {
        var hooked = Fish("Whale", FishRarity.Common, 100);
        Assert.Null(FishingCalculations.TrySelectPredator([hooked, Fish("Minnow", FishRarity.Common, 1), Fish("Shark", FishRarity.Epic, 500)], hooked, null, []));
    }
}
