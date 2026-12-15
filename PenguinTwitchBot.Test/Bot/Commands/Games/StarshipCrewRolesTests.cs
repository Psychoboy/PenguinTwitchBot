using PenguinTwitchBot.Bot.Commands.Games.Starship;

namespace PenguinTwitchBot.Test.Bot.Commands.Games;

public class StarshipCrewRolesTests
{
    [Fact]
    public void Create_ReturnsNullWhenDisabled()
    {
        Assert.Null(StarshipCrewRoles.Create(new StarshipCrewRoleSettings(), string.Empty));
        Assert.NotNull(StarshipCrewRoles.Create(new StarshipCrewRoleSettings { Enabled = true }, string.Empty));
    }

    [Fact]
    public void Settings_RejectDuplicateNamesAndOutOfRangeValues()
    {
        Assert.Throws<ArgumentException>(() => StarshipCrewRoleSettings.NormalizeAndValidate(new StarshipCrewRoleSettings
        {
            RoleNames = new() { [StarshipCrewRoleIds.Navigator] = "Captain" }
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => StarshipCrewRoleSettings.NormalizeAndValidate(new StarshipCrewRoleSettings { VotersPerRole = 0 }));
        Assert.Throws<ArgumentException>(() => StarshipCrewRoleSettings.NormalizeAndValidate(new StarshipCrewRoleSettings
        {
            Enabled = true,
            DisabledRoles = [.. StarshipCrewRoleIds.All]
        }));
    }

    [Fact]
    public void Settings_CustomNamesAndTags()
    {
        var settings = StarshipCrewRoleSettings.NormalizeAndValidate(new StarshipCrewRoleSettings
        {
            RoleNames = new() { [StarshipCrewRoleIds.Navigator] = "Pilot" },
            RoleShortTags = new() { [StarshipCrewRoleIds.Captain] = "cap" }
        });
        Assert.Equal("Pilot", settings.GetName(StarshipCrewRoleIds.Navigator));
        Assert.Equal("PIL", settings.GetShortTag(StarshipCrewRoleIds.Navigator));
        Assert.Equal("CAP", settings.GetShortTag(StarshipCrewRoleIds.Captain));
        Assert.Equal("SCI", settings.GetShortTag(StarshipCrewRoleIds.ScienceOfficer));
    }

    [Fact]
    public void FirstEvent_AssignsOnlyVotersAndScalesWithVoterCount()
    {
        var snapshot = CreateSnapshot(crewCount: 6);
        var resolved = Resolve(snapshot, 1, ["u1", "u2", "u3"]);

        var holders = ActiveHolders(snapshot);
        Assert.Equal(2, holders.Count);
        Assert.All(holders.Values, userId => Assert.Contains(userId, new[] { "u1", "u2", "u3" }));
        Assert.Contains(StarshipCrewRoleIds.Captain, holders.Keys);
        Assert.Contains(StarshipCrewRoleIds.Navigator, holders.Keys);
        Assert.Equal(2, resolved.RoleChanges.Count(change => change.Kind == StarshipCrewRoleChangeKinds.Assigned));
    }

    [Fact]
    public void NoVotes_AssignsNothingAndCountsNoMisses()
    {
        var snapshot = CreateSnapshot(crewCount: 3);
        Resolve(snapshot, 1, []);
        Assert.Empty(ActiveHolders(snapshot));

        Resolve(snapshot, 2, ["u1"]);
        var captain = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!;
        Resolve(snapshot, 3, []);
        Assert.Equal(0, captain.ConsecutiveMissedEvents);
    }

    [Fact]
    public void Assignment_IsDeterministicForTheSameSeed()
    {
        var first = CreateSnapshot(crewCount: 8, seed: 42);
        var second = CreateSnapshot(crewCount: 8, seed: 42);
        string[] voters = ["u1", "u2", "u3", "u4", "u5", "u6"];
        Resolve(first, 1, voters);
        Resolve(second, 1, voters);
        Assert.Equal(ActiveHolders(first), ActiveHolders(second));
    }

    [Fact]
    public void Handoff_AfterMissedEventsGoesToMostActiveVoter()
    {
        var snapshot = CreateSnapshot(crewCount: 4, votersPerRole: 10);
        Resolve(snapshot, 1, ["u1"]);
        Assert.Equal("u1", StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);

        Resolve(snapshot, 2, ["u2", "u3"]);
        Assert.Equal("u1", StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);

        var resolved = Resolve(snapshot, 3, ["u2", "u3"]);
        Assert.Equal("u2", StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);
        var handoff = Assert.Single(resolved.RoleChanges, change => change.Kind == StarshipCrewRoleChangeKinds.Handoff);
        Assert.Equal("u1", handoff.PreviousUserId);
    }

    [Fact]
    public void Handoff_MovesLowerRoleUpWhenNoFreeVoter()
    {
        var snapshot = CreateSnapshot(crewCount: 2, votersPerRole: 1);
        Resolve(snapshot, 1, ["u1", "u2"]);
        var captain = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId;
        var navigator = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Navigator)!.UserId;

        Resolve(snapshot, 2, [navigator]);
        var resolved = Resolve(snapshot, 3, [navigator]);

        Assert.Equal(navigator, StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);
        Assert.Null(StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Navigator));
        Assert.Contains(resolved.RoleChanges, change => change.Kind == StarshipCrewRoleChangeKinds.MovedUp && change.PreviousUserId == captain);
        Assert.Contains(resolved.RoleChanges, change => change.Kind == StarshipCrewRoleChangeKinds.Vacated && change.RoleId == StarshipCrewRoleIds.Navigator);
    }

    [Fact]
    public void InactiveVoters_AreNotCandidatesWhenActiveCrewOnly()
    {
        var snapshot = CreateSnapshot(crewCount: 3);
        Resolve(snapshot, 1, ["u1", "u2"], active: ["u2"]);
        Assert.Equal("u2", StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);
    }

    [Fact]
    public void ManualAssignment_IsPinnedAndMovesUserOutOfOtherRole()
    {
        var snapshot = CreateSnapshot(crewCount: 3, votersPerRole: 1);
        Resolve(snapshot, 1, ["u1", "u2"]);
        var navigator = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Navigator)!.UserId;

        StarshipCrewRoles.AssignManually(snapshot, StarshipCrewRoleIds.Captain, navigator);
        Assert.Equal(navigator, StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);
        Assert.Null(StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Navigator));

        Resolve(snapshot, 2, ["u3"]);
        Resolve(snapshot, 3, ["u3"]);
        Resolve(snapshot, 4, ["u3"]);
        Assert.Equal(navigator, StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain)!.UserId);
    }

    [Fact]
    public void ManualClear_KeepVacantBlocksAutoFill()
    {
        var snapshot = CreateSnapshot(crewCount: 3);
        Resolve(snapshot, 1, ["u1"]);
        StarshipCrewRoles.ClearManually(snapshot, StarshipCrewRoleIds.Captain, keepVacant: true);

        Resolve(snapshot, 2, ["u1", "u2"]);
        Assert.Null(StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Captain));
        Assert.NotNull(StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Navigator));

        StarshipCrewRoles.AssignManually(snapshot, StarshipCrewRoleIds.Captain, "u3");
        Assert.Empty(snapshot.CrewRoles!.HeldVacantRoles);
    }

    [Fact]
    public void ManualAssignment_RejectsNonCrewAndUnavailableRoles()
    {
        var snapshot = CreateSnapshot(crewCount: 2);
        Assert.Throws<InvalidOperationException>(() => StarshipCrewRoles.AssignManually(snapshot, StarshipCrewRoleIds.Captain, "stranger"));
        Assert.Throws<InvalidOperationException>(() => StarshipCrewRoles.AssignManually(snapshot, StarshipCrewRoleIds.Engineer, "u1"));
    }

    [Fact]
    public void ShipRoles_OnlyAvailableWithShipSystems()
    {
        var withoutShip = CreateSnapshot(crewCount: 1);
        Assert.DoesNotContain(StarshipCrewRoleIds.Engineer, StarshipCrewRoles.AvailableRoles(withoutShip));
        var withShip = CreateSnapshot(crewCount: 1, shipSystems: true);
        Assert.Contains(StarshipCrewRoleIds.Engineer, StarshipCrewRoles.AvailableRoles(withShip));
        Assert.Contains(StarshipCrewRoleIds.Quartermaster, StarshipCrewRoles.AvailableRoles(withShip));
    }

    [Fact]
    public void CaptainTieBreak_OnlyWhenCaptainVotedForALeader()
    {
        var snapshot = CreateSnapshot(crewCount: 3);
        Resolve(snapshot, 1, ["u1"]);
        var expeditionEvent = new StarshipExpeditionEventSnapshot { Sequence = 2 };
        expeditionEvent.Votes.Add(new StarshipEventVoteSnapshot { UserId = "u1", ChoiceId = "b" });

        Assert.Equal("b", StarshipCrewRoles.ChooseCaptainTieBreak(snapshot, expeditionEvent, ["a", "b"]));
        Assert.Equal("u1", expeditionEvent.RoleTieBreakUserId);

        var other = new StarshipExpeditionEventSnapshot { Sequence = 3 };
        other.Votes.Add(new StarshipEventVoteSnapshot { UserId = "u1", ChoiceId = "c" });
        Assert.Null(StarshipCrewRoles.ChooseCaptainTieBreak(snapshot, other, ["a", "b"]));
        Assert.Empty(other.RoleTieBreakUserId);
    }

    [Fact]
    public void StepModifiers_ApplyOnlyWhenHolderVoted()
    {
        var snapshot = CreateSnapshot(crewCount: 6, votersPerRole: 1, shipSystems: true);
        Resolve(snapshot, 1, ["u1", "u2", "u3", "u4", "u5"]);
        var navigator = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Navigator)!.UserId;
        var engineer = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Engineer)!.UserId;

        var expeditionEvent = new StarshipExpeditionEventSnapshot { Sequence = 2 };
        expeditionEvent.Votes.Add(new StarshipEventVoteSnapshot { UserId = navigator, ChoiceId = "a" });
        StarshipCrewRoles.RecordStepVoters(expeditionEvent);
        StarshipCrewRoles.ApplyStepModifiers(snapshot, expeditionEvent);
        Assert.Equal(3, expeditionEvent.RoleSuccessModifierPercent);
        Assert.Equal(0, expeditionEvent.RoleHullDamageReductionPercent);

        expeditionEvent.Votes.Clear();
        expeditionEvent.Votes.Add(new StarshipEventVoteSnapshot { UserId = engineer, ChoiceId = "a" });
        StarshipCrewRoles.RecordStepVoters(expeditionEvent);
        StarshipCrewRoles.ApplyStepModifiers(snapshot, expeditionEvent);
        Assert.Equal(3, expeditionEvent.RoleSuccessModifierPercent);
        Assert.Equal(20, expeditionEvent.RoleHullDamageReductionPercent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CaptainTieBreak_CreditsTheCaptainWhoBrokeItAfterARoleChange(bool reassign)
    {
        var snapshot = CreateSnapshot(crewCount: 3);
        Resolve(snapshot, 1, ["u1"]);
        var expeditionEvent = new StarshipExpeditionEventSnapshot { Sequence = 2 };
        expeditionEvent.Votes.Add(new StarshipEventVoteSnapshot { UserId = "u1", ChoiceId = "b" });
        expeditionEvent.Votes.Add(new StarshipEventVoteSnapshot { UserId = "u2", ChoiceId = "a" });
        StarshipCrewRoles.RecordStepVoters(expeditionEvent);
        StarshipCrewRoles.ChooseCaptainTieBreak(snapshot, expeditionEvent, ["a", "b"]);

        if (reassign) StarshipCrewRoles.AssignManually(snapshot, StarshipCrewRoleIds.Captain, "u2");
        else StarshipCrewRoles.ClearManually(snapshot, StarshipCrewRoleIds.Captain, keepVacant: true);
        StarshipCrewRoles.CompleteEvent(snapshot, expeditionEvent, new HashSet<string> { "u1", "u2" });

        var effect = Assert.Single(expeditionEvent.RoleEffects, item => item.RoleId == StarshipCrewRoleIds.Captain);
        Assert.Equal("u1", effect.UserId);
        Assert.True(effect.Mattered);
    }

    [Theory]
    [InlineData(StarshipExpeditionNarrative.OutcomeFailure, 1, 0, true)]
    [InlineData(StarshipExpeditionNarrative.OutcomePartialSuccess, 20, 0, true)]
    [InlineData(StarshipExpeditionNarrative.OutcomeFailure, 20, 100, false)]
    public void Engineer_IsCreditedOnlyWhenTheRoleReducedDamage(string outcome, int damage, int upgradeReduction, bool expected)
    {
        var snapshot = CreateSnapshot(crewCount: 5, votersPerRole: 1, shipSystems: true);
        Resolve(snapshot, 1, ["u1", "u2", "u3", "u4", "u5"]);
        if (upgradeReduction > 0)
            snapshot.ShipSystems!.ActiveUpgrades.Add(new StarshipShipUpgrade { Id = "plating", Name = "Plating", HullDamageReductionPercent = upgradeReduction });
        var expeditionEvent = new StarshipExpeditionEventSnapshot
        {
            Sequence = 2,
            OutcomeResult = outcome,
            ShipContext = new() { FailureEffect = new() { HullDelta = -damage } }
        };
        expeditionEvent.RoleVoterUserIds.Add(StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Engineer)!.UserId);
        StarshipCrewRoles.ApplyStepModifiers(snapshot, expeditionEvent);
        StarshipShipSystems.ResolveOutcomeEffect(snapshot.ShipSystems!, expeditionEvent, null, 100);
        StarshipCrewRoles.CompleteEvent(snapshot, expeditionEvent, new HashSet<string>());

        Assert.Equal(expected, expeditionEvent.RoleEffects.Single(item => item.RoleId == StarshipCrewRoleIds.Engineer).Mattered);
    }

    [Fact]
    public void ScienceOfficer_VotingAfterAScanDoesNotChangeTheRevealedTier()
    {
        var snapshot = CreateSnapshot(crewCount: 5, votersPerRole: 1, shipSystems: true);
        Resolve(snapshot, 1, ["u1", "u2", "u3", "u4", "u5"]);
        var officer = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.ScienceOfficer)!.UserId;

        var unscanned = new StarshipExpeditionEventSnapshot { Sequence = 2 };
        unscanned.Votes.Add(new StarshipEventVoteSnapshot { UserId = officer, ChoiceId = "a" });
        StarshipCrewRoles.ApplyStepModifiers(snapshot, unscanned);
        Assert.Equal(15, unscanned.RoleTopTierWeightBonusPercent);

        var scanned = new StarshipExpeditionEventSnapshot { Sequence = 2, RevealedRarity = "Rare" };
        scanned.Votes.Add(new StarshipEventVoteSnapshot { UserId = officer, ChoiceId = "a" });
        StarshipCrewRoles.RecordStepVoters(scanned);
        StarshipCrewRoles.ApplyStepModifiers(snapshot, scanned);
        Assert.Equal(0, scanned.RoleTopTierWeightBonusPercent);
        StarshipCrewRoles.CompleteEvent(snapshot, scanned, new HashSet<string>());
        Assert.False(scanned.RoleEffects.Single(item => item.RoleId == StarshipCrewRoleIds.ScienceOfficer).Mattered);
    }

    [Fact]
    public void Quartermaster_DiscountIsConsumedOnce()
    {
        var snapshot = CreateSnapshot(crewCount: 8, votersPerRole: 1, shipSystems: true);
        Resolve(snapshot, 1, ["u1", "u2", "u3", "u4", "u5"]);
        var quartermaster = StarshipCrewRoles.GetHolder(snapshot, StarshipCrewRoleIds.Quartermaster)!.UserId;

        Resolve(snapshot, 2, [quartermaster]);
        Assert.Equal(3, StarshipCrewRoles.ConsumeTravelDiscount(snapshot));
        Assert.Equal(0, StarshipCrewRoles.ConsumeTravelDiscount(snapshot));
    }

    [Fact]
    public void EndOfVoyageBonus_PaysHoldersWhoVotedInLastEventOnce()
    {
        var pointTypeId = Guid.NewGuid();
        var snapshot = CreateSnapshot(crewCount: 3, votersPerRole: 1, configure: rules =>
        {
            rules.EndOfVoyageBonusEnabled = true;
            rules.EndOfVoyageBonusPointTypeId = pointTypeId;
            rules.EndOfVoyageBonusAmount = 50;
        });
        Resolve(snapshot, 1, ["u1", "u2"]);
        var last = Resolve(snapshot, 2, ["u1"]);

        var paid = StarshipCrewRoles.PayEndOfVoyageBonus(snapshot, last);
        Assert.Single(paid);
        Assert.Equal(50, snapshot.Crew.Single(member => member.UserId == "u1").UnbankedBalances.Single(balance => balance.PointTypeId == pointTypeId).Amount);
        Assert.Empty(StarshipCrewRoles.PayEndOfVoyageBonus(snapshot, last));
    }

    [Fact]
    public void FormatName_PrefixesRoleName()
    {
        var snapshot = CreateSnapshot(crewCount: 2, configure: rules => rules.RoleNames[StarshipCrewRoleIds.Captain] = "Skipper");
        Resolve(snapshot, 1, ["u1"]);
        Assert.Equal("Skipper User1", StarshipCrewRoles.FormatName(snapshot, "u1", "User1"));
        Assert.Equal("User2", StarshipCrewRoles.FormatName(snapshot, "u2", "User2"));
        Assert.Equal(StarshipCrewRoleIds.Captain, StarshipCrewRoles.ResolveRoleId(snapshot, "skipper"));
    }

    [Fact]
    public void FinalEvent_DoesNotHandOutRoles()
    {
        var snapshot = CreateSnapshot(crewCount: 2);
        snapshot.Status = StarshipExpeditionStatus.Returned;
        Assert.Empty(Resolve(snapshot, 1, ["u1", "u2"]).RoleChanges);
        Assert.Empty(ActiveHolders(snapshot));
    }

    [Fact]
    public void TtsOutcome_SpeaksCaptainTieBreak()
    {
        var expeditionEvent = new StarshipExpeditionEventSnapshot { Title = "Route Choice" };
        expeditionEvent.RoleEffects.Add(new() { RoleId = StarshipCrewRoleIds.Captain, RoleName = "Skipper", DisplayName = "Psy", Mattered = true });
        expeditionEvent.RoleEffects.Add(new() { RoleId = StarshipCrewRoleIds.Navigator, RoleName = "Navigator", DisplayName = "Kat", Mattered = true, Summary = "+3% success" });
        Assert.Equal("Route Choice is complete. Skipper Psy broke the tie.", StarshipExpeditionNarrative.BuildTtsOutcomeMessage(expeditionEvent));
    }

    private static StarshipExpeditionSnapshot CreateSnapshot(
        int crewCount,
        int seed = 7,
        int votersPerRole = 2,
        bool shipSystems = false,
        Action<StarshipCrewRoleSettings>? configure = null)
    {
        var rules = new StarshipCrewRoleSettings { Enabled = true, VotersPerRole = votersPerRole };
        configure?.Invoke(rules);
        var snapshot = new StarshipExpeditionSnapshot
        {
            Seed = seed,
            ActiveCrewRewardsOnly = true,
            ShipSystems = shipSystems ? StarshipShipSystems.Create(new StarshipShipSystemsSettings()) : null,
            CrewRoles = StarshipCrewRoles.Create(rules, "Credits")
        };
        for (var index = 1; index <= crewCount; index++)
            snapshot.Crew.Add(new StarshipCrewMemberSnapshot { UserId = $"u{index}", UserName = $"user{index}", DisplayName = $"User{index}" });
        return snapshot;
    }

    private static StarshipExpeditionEventSnapshot Resolve(
        StarshipExpeditionSnapshot snapshot,
        int sequence,
        IReadOnlyList<string> voters,
        IReadOnlyList<string>? active = null)
    {
        var expeditionEvent = new StarshipExpeditionEventSnapshot { Sequence = sequence };
        expeditionEvent.RoleVoterUserIds.AddRange(voters);
        StarshipCrewRoles.CompleteEvent(snapshot, expeditionEvent,
            (active ?? snapshot.Crew.Select(member => member.UserId).ToList()).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return expeditionEvent;
    }

    private static Dictionary<string, string> ActiveHolders(StarshipExpeditionSnapshot snapshot) =>
        snapshot.CrewRoles!.Assignments
            .Where(item => item.EndedAtSequence == null)
            .ToDictionary(item => item.RoleId, item => item.UserId);
}
