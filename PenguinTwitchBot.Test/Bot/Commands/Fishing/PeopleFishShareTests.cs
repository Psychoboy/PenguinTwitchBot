using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing;

public class PeopleFishShareTests
{
    private static readonly Dictionary<string, int> Shares = new()
    {
        [PeopleFishRoles.Moderator] = 25,
        [PeopleFishRoles.Vip] = 25,
    };

    [Fact]
    public void WithoutPeopleFish_EveryFishInATierSplitsItEvenly()
    {
        var pool = Normal(FishRarity.Legendary, 4);

        var shares = FishingCalculations.ComputeShareOfTier(pool, Shares);

        Assert.All(pool, fish => Assert.Equal(0.25, shares[fish], 6));
    }

    [Fact]
    public void PeopleFishOfARoleTogetherGetTheRoleShare()
    {
        var normal = Normal(FishRarity.Legendary, 20);
        var vips = new[] { Person(FishRarity.Legendary, PeopleFishRoles.Vip), Person(FishRarity.Legendary, PeopleFishRoles.Vip) };
        var pool = normal.Concat(vips).ToList();

        var shares = FishingCalculations.ComputeShareOfTier(pool, Shares);

        Assert.All(vips, fish => Assert.Equal(0.125, shares[fish], 6));
        Assert.All(normal, fish => Assert.Equal(0.75 / 20, shares[fish], 6));
    }

    [Fact]
    public void ATierWithOnlyPeopleFishGivesThemAllOfIt()
    {
        var pool = new List<FishType> { Person(FishRarity.Mythical, PeopleFishRoles.Moderator), Person(FishRarity.Mythical, PeopleFishRoles.Moderator) };

        var shares = FishingCalculations.ComputeShareOfTier(pool, Shares);

        Assert.All(pool, fish => Assert.Equal(0.5, shares[fish], 6));
    }

    [Fact]
    public void SharesOverOneHundredPercentAreScaledDown()
    {
        var mod = Person(FishRarity.Epic, PeopleFishRoles.Moderator);
        var vip = Person(FishRarity.Epic, PeopleFishRoles.Vip);
        var normal = Normal(FishRarity.Epic, 1)[0];
        var shares = FishingCalculations.ComputeShareOfTier([mod, vip, normal], new Dictionary<string, int>
        {
            [PeopleFishRoles.Moderator] = 80,
            [PeopleFishRoles.Vip] = 80,
        });

        Assert.Equal(0.5, shares[mod], 6);
        Assert.Equal(0.5, shares[vip], 6);
        Assert.Equal(0, shares[normal], 6);
    }

    [Fact]
    public void EffectiveWeights_KeepSmallSharesAndLeaveOutZeroShareFish()
    {
        var normal = Normal(FishRarity.Mythical, 1)[0];
        var subs = Enumerable.Range(0, 100).Select(_ => Person(FishRarity.Mythical, PeopleFishRoles.Subscriber)).ToList();
        var pool = subs.Append(normal).ToList();

        var small = FishingCalculations.ComputeEffectiveFishWeights(pool, new FishingSettings
        {
            PersonSharePercents = new Dictionary<string, int> { [PeopleFishRoles.Subscriber] = 1 },
        }, []);
        var subTotal = small.Where(w => w.Fish.PersonUserId != null).Sum(w => w.Weight);
        Assert.Equal(0.01, subTotal / small.Sum(w => w.Weight), 6);

        var full = FishingCalculations.ComputeEffectiveFishWeights(pool, new FishingSettings
        {
            PersonSharePercents = new Dictionary<string, int> { [PeopleFishRoles.Subscriber] = 100 },
        }, []);
        Assert.DoesNotContain(full, w => ReferenceEquals(w.Fish, normal));
    }

    [Fact]
    public void PeopleFishOfARoleWithNoShareCountAsNormalFish()
    {
        var sub = Person(FishRarity.Epic, PeopleFishRoles.Subscriber);
        var pool = Normal(FishRarity.Epic, 3).Append(sub).ToList();

        var shares = FishingCalculations.ComputeShareOfTier(pool, Shares);

        Assert.All(pool, fish => Assert.Equal(0.25, shares[fish], 6));
    }

    [Fact]
    public void SharesDoNotChangeHowOftenEachRarityIsCaught()
    {
        var pool = Normal(FishRarity.Common, 5)
            .Concat(Normal(FishRarity.Legendary, 10))
            .Append(Person(FishRarity.Legendary, PeopleFishRoles.Vip))
            .Append(Person(FishRarity.Mythical, PeopleFishRoles.Moderator))
            .ToList();

        var even = TierTotals(FishingCalculations.ComputeEffectiveFishWeights(pool, new FishingSettings(), []));
        var shared = TierTotals(FishingCalculations.ComputeEffectiveFishWeights(pool, new FishingSettings { PersonSharePercents = Shares }, []));

        Assert.Equal(even.Keys, shared.Keys);
        Assert.All(even, tier => Assert.Equal(tier.Value, shared[tier.Key], 6));
    }

    private static Dictionary<FishRarity, double> TierTotals(List<(FishType Fish, double Weight)> weights) =>
        weights.GroupBy(w => w.Fish.Rarity).ToDictionary(g => g.Key, g => g.Sum(w => w.Weight));

    private static List<FishType> Normal(FishRarity rarity, int count) =>
        Enumerable.Range(0, count).Select(_ => new FishType { Id = Guid.NewGuid(), Rarity = rarity }).ToList();

    private static FishType Person(FishRarity rarity, string role) =>
        new() { Id = Guid.NewGuid(), Rarity = rarity, PersonUserId = Guid.NewGuid().ToString(), PersonRole = role };
}
