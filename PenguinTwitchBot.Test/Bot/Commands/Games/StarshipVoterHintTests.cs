using PenguinTwitchBot.Bot.Commands.Games.Starship;

namespace PenguinTwitchBot.Test.Bot.Commands.Games;

public class StarshipVoterHintTests
{
    private static StarshipExpeditionEventSnapshot CreateEvent(StarshipEventStepDefinition? end = null) => new()
    {
        EventType = "Custom",
        ShipContext = new(),
        StepDefinitions =
        [
            new() { StepId = "beat", Type = StarshipEventStepType.Automatic, NextStepId = "vote" },
            new() { StepId = "vote", Type = StarshipEventStepType.Vote },
            end ?? new() { StepId = "end", Type = StarshipEventStepType.End }
        ]
    };

    private static string Describe(StarshipEventChoiceSnapshot choice, StarshipEventStepDefinition? end = null) =>
        StarshipExpeditionNarrative.DescribeForVoters(CreateEvent(end), choice);

    private static HashSet<string> CollectClues(StarshipEventChoiceSnapshot choice, StarshipEventStepDefinition? end = null)
    {
        var clues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var sequence = 0; sequence < 200; sequence++)
        {
            var template = CreateEvent(end);
            var expeditionEvent = new StarshipExpeditionEventSnapshot
            {
                EventType = template.EventType, Sequence = sequence, ShipContext = new(), StepDefinitions = template.StepDefinitions
            };
            var hint = StarshipExpeditionNarrative.DescribeForVoters(expeditionEvent, choice);
            Assert.Equal(hint, StarshipExpeditionNarrative.DescribeForVoters(expeditionEvent, choice));
            var parts = hint.Split(", ");
            Assert.InRange(parts.Length, 1, 2);
            clues.UnionWith(parts);
        }
        return clues;
    }

    [Theory]
    [InlineData(10, 100, 100, "end", "Looks fairly safe", "Looks risky")]
    [InlineData(0, 50, 80, "end", "May not pay as much", "Could pay off well")]
    [InlineData(-15, 160, 150, "beat", "Looks risky", "Looks fairly safe")]
    [InlineData(-15, 160, 150, "beat", "Could pay off well", "May not pay as much")]
    [InlineData(-15, 160, 150, "beat", "There may be more to this", "Hard to call")]
    [InlineData(0, 100, 100, "end", "Hard to call", "There may be more to this")]
    [InlineData(10, 150, 100, "end", "Could go either way", "Looks risky")]
    public void Clues_PointTheRightWay(int success, int risk, int reward, string next, string expected, string misleading)
    {
        var clues = CollectClues(new()
        {
            NextStepId = next, SuccessChanceModifierPercent = success, RiskMultiplierPercent = risk, RewardMultiplierPercent = reward
        });
        Assert.Contains(expected, clues);
        Assert.DoesNotContain(misleading, clues);
    }

    [Theory]
    [InlineData(StarshipExpeditionNarrative.OutcomeNeutral, "Probably nothing to gain")]
    [InlineData(StarshipExpeditionNarrative.OutcomeSuccess, "Looks promising")]
    public void Clues_ForFixedOutcomesIgnoreRiskAndReward(string outcome, string expected)
    {
        var clues = CollectClues(
            new() { NextStepId = "end", RiskMultiplierPercent = 200, RewardMultiplierPercent = 200 },
            new() { StepId = "end", Type = StarshipEventStepType.End, FixedOutcome = outcome });
        Assert.Contains(expected, clues);
        Assert.DoesNotContain("Looks risky", clues);
        Assert.DoesNotContain("Could pay off well", clues);
    }

    [Theory]
    [InlineData(StarshipExpeditionNarrative.OutcomeFailure)]
    [InlineData(StarshipExpeditionNarrative.OutcomeCriticalFailure)]
    public void Clues_ForFixedFailuresWarnOfDanger(string outcome) =>
        Assert.Equal(["Could be dangerous", "Looks risky", "Might not go smoothly"], CollectClues(
            new() { NextStepId = "end", EndsWithoutReward = true, RewardMultiplierPercent = 200 },
            new() { StepId = "end", Type = StarshipEventStepType.End, FixedOutcome = outcome }).Order());

    [Theory]
    [InlineData(0, 4, null, true)]
    [InlineData(0, null, 4, true)]
    [InlineData(5, null, null, true)]
    [InlineData(5, 0, 0, false)]
    [InlineData(0, null, null, false)]
    public void Clues_IncludeTheSuppliesCostOfTheStepsAhead(int defaultCost, int? automaticCost, int? voteCost, bool expected)
    {
        var shown = Enumerable.Range(0, 50).Any(sequence => StarshipExpeditionNarrative.DescribeForVoters(new()
        {
            EventType = "Custom", Sequence = sequence, ShipContext = new(), DefaultStepSuppliesCost = defaultCost,
            StepDefinitions =
            [
                new() { StepId = "beat", Type = StarshipEventStepType.Automatic, NextStepId = "vote", SuppliesCostOverride = automaticCost },
                new() { StepId = "vote", Type = StarshipEventStepType.Vote, SuppliesCostOverride = voteCost }
            ]
        }, new() { NextStepId = "beat" }).Contains("may use up supplies", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Clues_BlankEndingRouteFallsBackToTheChoiceRoute() =>
        Assert.Equal(["Could change our course"], CollectClues(
            new() { NextStepId = "end", TargetRoute = "Core Route" },
            new() { StepId = "end", Type = StarshipEventStepType.End, TargetRoute = "" }));

    [Fact]
    public void Clues_CoverRarityShipEffectsAndEndingConsequences()
    {
        Assert.Subset(CollectClues(new() { NextStepId = "vote", RevealsRarity = true, ShipEffect = new() { SuppliesCost = 5 } }),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Might reveal what's here", "May use up supplies", "There may be more to this" });
        Assert.Equal(["Could help the ship"], CollectClues(new() { NextStepId = "end", ShipEffect = new() { HullDelta = 5 } }));
        Assert.Equal(3, CollectClues(new() { NextStepId = "end" }, new()
        {
            StepId = "end", Type = StarshipEventStepType.End, GrantedUpgrade = new() { Id = "a", Name = "A" },
            TargetRoute = "Core Route", CompletesVoyageEarly = true
        }).Count);
    }

    [Fact]
    public void Clues_EndStepOverridesReplaceChoiceMultipliers()
    {
        var clues = CollectClues(
            new() { NextStepId = "end", RiskMultiplierPercent = 50, RewardMultiplierPercent = 150 },
            new() { StepId = "end", Type = StarshipEventStepType.End, RiskMultiplierOverridePercent = 150, RewardMultiplierOverridePercent = 50 });
        Assert.Contains("Looks risky", clues);
        Assert.Contains("May not pay as much", clues);
        Assert.DoesNotContain("Looks fairly safe", clues);
    }

    [Fact]
    public void WrittenHint_ReplacesGeneratedHintInChatAndOverlay()
    {
        var expeditionEvent = CreateEvent();
        expeditionEvent.Choices = [new() { ChoiceId = "go", Label = "Go", NextStepId = "vote", Hint = "Trust me" }];

        Assert.Equal("1) Go [Trust me]", StarshipExpeditionNarrative.FormatChoices(expeditionEvent));
        Assert.Equal("Trust me", StarshipOverlayEventSnapshot.From(expeditionEvent, null).Choices.Single().Hint);
    }

    [Fact]
    public void BundledEvents_NeverRevealNumbers()
    {
        var examples = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "PenguinTwitchBot", "wwwroot", "help", "starship", "examples"));
        var definitions = StarshipEventCatalog.CreateDefaults()
            .Concat(StarshipStarterEvents.FileNames.Select(file => StarshipEventDocument.Read(File.ReadAllText(Path.Combine(examples, file)))));

        foreach (var definition in definitions)
        {
            var expeditionEvent = new StarshipExpeditionEventSnapshot
            {
                EventType = definition.EventType, ShipContext = new(), StepDefinitions = definition.Steps, ChoicePool = definition.Choices
            };
            Assert.All(StarshipRewardResolver.AllChoices(expeditionEvent), choice =>
                Assert.DoesNotMatch(@"[\d%]", StarshipExpeditionNarrative.DescribeForVoters(expeditionEvent, choice)));
        }
    }
}
