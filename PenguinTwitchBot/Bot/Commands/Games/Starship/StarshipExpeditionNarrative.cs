using System.Globalization;

namespace PenguinTwitchBot.Bot.Commands.Games.Starship;

/// <summary>
/// Builds the human-readable feedback (choice hints, event outcomes, voyage summaries) shared by chat and the overlay.
/// </summary>
public static class StarshipExpeditionNarrative
{
    public const string OutcomeCriticalSuccess = "CriticalSuccess";
    public const string OutcomeSuccess = "Success";
    public const string OutcomePartialSuccess = "PartialSuccess";
    public const string OutcomeNeutral = "Neutral";
    public const string OutcomeFailure = "Failure";
    public const string OutcomeCriticalFailure = "CriticalFailure";
    public const string OutcomePassed = "Passed";

    public static IReadOnlyList<string> AllOutcomes { get; } =
    [
        OutcomeCriticalSuccess,
        OutcomeSuccess,
        OutcomePartialSuccess,
        OutcomeNeutral,
        OutcomeFailure,
        OutcomeCriticalFailure,
        OutcomePassed
    ];

    public static bool IsPositiveOutcome(string? outcome) =>
        outcome is OutcomeCriticalSuccess or OutcomeSuccess or OutcomePartialSuccess;

    public static bool IsNegativeOutcome(string? outcome) =>
        outcome is OutcomeFailure or OutcomeCriticalFailure;

    public static string FormatOutcomeLabel(string? outcome) => outcome switch
    {
        OutcomeCriticalSuccess => "CRITICAL SUCCESS",
        OutcomeSuccess => "SUCCESS",
        OutcomePartialSuccess => "PARTIAL SUCCESS",
        OutcomeNeutral => "NEUTRAL",
        OutcomeFailure => "FAILED",
        OutcomeCriticalFailure => "CRITICAL FAILURE",
        OutcomePassed => "PASSED",
        _ => outcome ?? string.Empty
    };

    public static string FormatMultiplier(int percent) =>
        (percent / 100m).ToString("0.##", CultureInfo.InvariantCulture);

    public static string DescribeEffects(StarshipEventChoiceSnapshot choice)
    {
        var parts = new List<string>();
        if (choice.RevealsRarity) parts.Add("reveals rarity");
        if (choice.SuccessChanceModifierPercent != 0)
            parts.Add($"{choice.SuccessChanceModifierPercent.ToString("+#;-#", CultureInfo.InvariantCulture)}% success");
        if (choice.RewardMultiplierPercent != 100) parts.Add($"rewards x{FormatMultiplier(choice.RewardMultiplierPercent)}");
        if (choice.RiskMultiplierPercent != 100) parts.Add($"risk x{FormatMultiplier(choice.RiskMultiplierPercent)}");
        if (choice.IsRisky) parts.Add("commits - can lose unbanked points");
        if (!string.IsNullOrWhiteSpace(choice.Hint)) parts.Add(choice.Hint);
        return string.Join(", ", parts);
    }

    private static readonly string[] SaferClues = ["Looks fairly safe", "Seems like the careful option", "Could be the steadier bet"];
    private static readonly string[] RiskierClues = ["Looks risky", "Could be dangerous", "Might not go smoothly"];
    private static readonly string[] BiggerHaulClues = ["Could pay off well", "Might be worth the trouble", "Could be a bigger prize"];
    private static readonly string[] SmallerHaulClues = ["May not pay as much", "Could be a modest haul", "Might leave something behind"];
    private static readonly string[] RevealClues = ["Might reveal what's here", "Could turn up something useful", "May answer a few questions"];
    private static readonly string[] ContinueClues = ["There may be more to this", "Might lead to something else", "Probably not the end of it"];
    private static readonly string[] NoGainClues = ["Probably nothing to gain", "Might be a missed chance", "Likely an uneventful end"];
    private static readonly string[] GoodEndingClues = ["Looks promising", "Could work out nicely"];
    private static readonly string[] UnclearClues = ["Could go either way", "Hard to call", "Anyone's guess"];

    /// <summary>
    /// What voters see next to a choice: the streamer's own hint, or up to two true but incomplete clues.
    /// Which clues are shown varies between events, and stays the same for the whole vote.
    /// </summary>
    public static string DescribeForVoters(StarshipExpeditionEventSnapshot expeditionEvent, StarshipEventChoiceSnapshot choice)
    {
        if (!string.IsNullOrWhiteSpace(choice.Hint)) return choice.Hint;
        if (expeditionEvent.EventType == "RouteChoice") return string.Empty;
        if (expeditionEvent.EventType == "StationStop")
        {
            if (expeditionEvent.ShipContext == null) return string.Empty;
            return choice.ChoiceId switch
            {
                "resupply" => "Restores supplies",
                "repair" => "Repairs the hull, uses supplies",
                "continue" => "May improve the next event's odds",
                _ => string.Empty
            };
        }

        int Roll(string purpose, int count) => StarshipExpeditionStory.StableIndex(0, expeditionEvent.Sequence,
            $"hint-{purpose}:{expeditionEvent.EventId:N}:{expeditionEvent.CurrentStepId}:{expeditionEvent.StepNumber}:{choice.ChoiceId}", count);

        var clues = FindClues(expeditionEvent, choice);
        while (clues.Count > 2) clues.RemoveAt(Roll($"drop-{clues.Count}", clues.Count));
        var texts = clues.Select((variants, index) => variants[Roll($"text-{index}", variants.Length)])
            .Select((text, index) => index == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..]);
        return string.Join(", ", texts);
    }

    private static List<string[]> FindClues(StarshipExpeditionEventSnapshot expeditionEvent, StarshipEventChoiceSnapshot choice)
    {
        var (nextStep, stepCostsSupplies) = FindNextVoteOrEnd(expeditionEvent, choice);
        var continues = choice.ContinuesEvent || nextStep?.Type == StarshipEventStepType.Vote;
        var endStep = continues ? null : nextStep;
        var hasFixedOutcome = !string.IsNullOrEmpty(endStep?.FixedOutcome);
        var passes = !continues && !hasFixedOutcome && (choice.EndsWithoutReward ||
            !choice.IsRisky && StarshipRewardResolver.AllChoices(expeditionEvent).Any(item => item.IsRisky));
        var hasShip = expeditionEvent.ShipContext != null;

        var clues = new List<string[]>();
        if (IsNegativeOutcome(endStep?.FixedOutcome)) clues.Add(RiskierClues);
        else if (hasFixedOutcome) clues.Add(IsPositiveOutcome(endStep!.FixedOutcome) ? GoodEndingClues : NoGainClues);
        else if (passes) clues.Add(NoGainClues);
        else AddRiskAndReward(clues, choice, endStep);
        if (choice.RevealsRarity) clues.Add(RevealClues);
        if (hasShip && (choice.ShipEffect is { HullDelta: > 0 } or { SuppliesDelta: > 0 })) clues.Add(["Could help the ship"]);
        if (hasShip && (stepCostsSupplies || choice.ShipEffect is { SuppliesCost: > 0 })) clues.Add(["May use up supplies"]);
        if (continues) clues.Add(ContinueClues);
        if (hasShip && !continues && (endStep?.GrantedUpgrade ?? choice.GrantedUpgrade) != null) clues.Add(["Might turn up something for the ship"]);
        if (!continues && (!string.IsNullOrWhiteSpace(endStep?.TargetRoute) || !string.IsNullOrWhiteSpace(choice.TargetRoute))) clues.Add(["Could change our course"]);
        if (endStep?.CompletesVoyageEarly == true) clues.Add(["Might cut the voyage short"]);
        if (clues.Count == 0) clues.Add(UnclearClues);
        return clues;
    }

    private static void AddRiskAndReward(List<string[]> clues, StarshipEventChoiceSnapshot choice, StarshipEventStepDefinition? endStep)
    {
        var riskPercent = endStep?.RiskMultiplierOverridePercent ?? choice.RiskMultiplierPercent;
        var rewardPercent = endStep?.RewardMultiplierOverridePercent ?? choice.RewardMultiplierPercent;
        var safer = choice.SuccessChanceModifierPercent > 0 || riskPercent < 100;
        var riskier = choice.IsRisky || choice.SuccessChanceModifierPercent < 0 || riskPercent > 100;
        if (safer != riskier) clues.Add(safer ? SaferClues : RiskierClues);
        if (rewardPercent != 100) clues.Add(rewardPercent > 100 ? BiggerHaulClues : SmallerHaulClues);
    }

    private static (StarshipEventStepDefinition? Step, bool CostsSupplies) FindNextVoteOrEnd(
        StarshipExpeditionEventSnapshot expeditionEvent, StarshipEventChoiceSnapshot choice)
    {
        var nextStepId = choice.NextStepId;
        var costsSupplies = false;
        for (var visited = 0; visited < expeditionEvent.StepDefinitions.Count; visited++)
        {
            var step = expeditionEvent.StepDefinitions.FirstOrDefault(item => item.StepId == nextStepId);
            if (step == null) break;
            costsSupplies |= (step.SuppliesCostOverride ?? expeditionEvent.DefaultStepSuppliesCost) > 0;
            if (step.Type != StarshipEventStepType.Automatic) return (step, costsSupplies);
            nextStepId = step.NextStepId;
        }
        return (null, costsSupplies);
    }

    public static string FormatChoices(StarshipExpeditionEventSnapshot expeditionEvent) =>
        string.Join(" ", expeditionEvent.Choices.Select((choice, index) =>
        {
            var hint = DescribeForVoters(expeditionEvent, choice);
            return hint.Length == 0 ? $"{index + 1}) {choice.Label}" : $"{index + 1}) {choice.Label} [{hint}]";
        }));

    public static string FormatPath(StarshipExpeditionEventSnapshot expeditionEvent) =>
        string.Join(" > ", expeditionEvent.Path.Select(step => step.Label));

    public static IReadOnlyList<string> BuildEventLines(
        StarshipExpeditionEventSnapshot expeditionEvent,
        bool includeStory = true,
        bool includeCrewPath = true)
    {
        var lines = new List<string>();
        if (includeStory && !string.IsNullOrWhiteSpace(expeditionEvent.OutcomeStory))
            lines.Add(expeditionEvent.OutcomeStory);
        if (includeCrewPath && expeditionEvent.Path.Count > 1)
            lines.Add($"Crew path: {FormatPath(expeditionEvent)}.");

        var earned = AverageByPointType(expeditionEvent.RewardOutcomes, outcome => outcome.EarnedAmount);
        var lost = AverageByPointType(expeditionEvent.RewardOutcomes, outcome => outcome.LostAmount);
        switch (expeditionEvent.OutcomeResult)
        {
            case OutcomeCriticalSuccess:
                lines.Add(string.IsNullOrEmpty(expeditionEvent.OutcomeRarity) ? "CRITICAL SUCCESS!" : $"CRITICAL SUCCESS - {expeditionEvent.OutcomeRarity} find!");
                lines.Add(earned.Count == 0
                    ? expeditionEvent.ShipContext is { HasRewards: false } ? "Points rewards are disabled for this event." : "No rewards were paid out (caps reached or crew inactive)."
                    : $"Earned {FormatAmounts(earned)} average per eligible crew member (unbanked until a station stop or voyage end).");
                break;
            case OutcomeSuccess:
                lines.Add(string.IsNullOrEmpty(expeditionEvent.OutcomeRarity) ? "SUCCESS." : $"SUCCESS - {expeditionEvent.OutcomeRarity} find.");
                lines.Add(earned.Count == 0
                    ? expeditionEvent.ShipContext is { HasRewards: false } ? "Points rewards are disabled for this event." : "No rewards were paid out (caps reached or crew inactive)."
                    : $"Earned {FormatAmounts(earned)} average per eligible crew member (unbanked until a station stop or voyage end).");
                break;
            case OutcomePartialSuccess:
                lines.Add(string.IsNullOrEmpty(expeditionEvent.OutcomeRarity) ? "PARTIAL SUCCESS - mixed outcome." : $"PARTIAL SUCCESS - {expeditionEvent.OutcomeRarity} find recovered at a cost.");
                if (earned.Count > 0)
                    lines.Add($"Earned {FormatAmounts(earned)} average per eligible crew member (unbanked until a station stop or voyage end).");
                if (lost.Count > 0)
                    lines.Add($"The crew lost {FormatAmounts(lost)} of unbanked points on average per eligible crew member.");
                break;
            case OutcomeNeutral:
                lines.Add("NEUTRAL - the encounter ended without gains or losses.");
                break;
            case OutcomeFailure:
                lines.Add(string.IsNullOrEmpty(expeditionEvent.OutcomeRarity) ? "FAILED - the encounter was unsuccessful." : $"FAILED - the {expeditionEvent.OutcomeRarity} find was lost.");
                if (lost.Count > 0)
                    lines.Add($"The crew lost {FormatAmounts(lost)} of unbanked points on average per eligible crew member.");
                break;
            case OutcomeCriticalFailure:
                lines.Add(string.IsNullOrEmpty(expeditionEvent.OutcomeRarity) ? "CRITICAL FAILURE - the encounter went badly wrong!" : $"CRITICAL FAILURE - the {expeditionEvent.OutcomeRarity} find was lost in the disaster!");
                if (lost.Count > 0)
                    lines.Add($"The crew lost {FormatAmounts(lost)} of unbanked points on average per eligible crew member.");
                break;
            case OutcomePassed:
                lines.Add("The crew passed - no risk, no reward.");
                break;
        }

        if (expeditionEvent.GrantedUpgrade is { } upgrade)
            lines.Add($"Salvaged upgrade: {upgrade.Name} ({upgrade.Describe()}).");
        if (!string.IsNullOrWhiteSpace(expeditionEvent.TransitionedToRoute))
            lines.Add($"Course updated: now following {expeditionEvent.TransitionedToRoute}.");

        if (expeditionEvent.ShipContext is { } ship)
            lines.Add($"Ship hull: {ship.HullBefore}/{ship.HullMaximum} -> {ship.HullAfter}/{ship.HullMaximum}. Supplies: {ship.SuppliesBefore}/100 -> {ship.SuppliesAfter}/100.");

        return lines;
    }

    public static string BuildEventMessage(StarshipExpeditionEventSnapshot expeditionEvent, bool includeCrewPath = true)
    {
        var lines = BuildEventLines(expeditionEvent, includeCrewPath: includeCrewPath);
        if (lines.Count == 0)
        {
            var choice = StarshipRewardResolver.FindResolvedChoice(expeditionEvent);
            return $"Starship event resolved: {expeditionEvent.Title}. Crew chose {choice?.Label ?? expeditionEvent.ResolvedChoiceId ?? "the default"}.";
        }

        return $"{expeditionEvent.Title} resolved. {string.Join(" ", lines)}";
    }

    public static string BuildChatEventMessage(StarshipExpeditionEventSnapshot expeditionEvent)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(expeditionEvent.OutcomeStory))
            lines.Add(expeditionEvent.OutcomeStory.Trim());
        lines.Add(expeditionEvent.OutcomeResult switch
        {
            OutcomeCriticalSuccess => string.IsNullOrWhiteSpace(expeditionEvent.OutcomeRarity)
                ? "CRITICAL SUCCESS!"
                : $"CRITICAL SUCCESS - {expeditionEvent.OutcomeRarity} find!",
            OutcomeSuccess => string.IsNullOrWhiteSpace(expeditionEvent.OutcomeRarity)
                ? "SUCCESS."
                : $"SUCCESS - {expeditionEvent.OutcomeRarity} find.",
            OutcomePartialSuccess => string.IsNullOrWhiteSpace(expeditionEvent.OutcomeRarity)
                ? "PARTIAL SUCCESS - mixed outcome."
                : $"PARTIAL SUCCESS - {expeditionEvent.OutcomeRarity} find.",
            OutcomeNeutral => "NEUTRAL - no reward or loss.",
            OutcomeFailure => string.IsNullOrWhiteSpace(expeditionEvent.OutcomeRarity)
                ? "FAILED - the encounter was unsuccessful."
                : $"FAILED - the {expeditionEvent.OutcomeRarity} find was lost.",
            OutcomeCriticalFailure => string.IsNullOrWhiteSpace(expeditionEvent.OutcomeRarity)
                ? "CRITICAL FAILURE - heavy losses!"
                : $"CRITICAL FAILURE - the {expeditionEvent.OutcomeRarity} find was lost!",
            OutcomePassed => "The crew passed - no risk, no reward.",
            _ => "The event ended."
        });

        var earned = AverageByPointType(expeditionEvent.RewardOutcomes, outcome => outcome.EarnedAmount);
        var lost = AverageByPointType(expeditionEvent.RewardOutcomes, outcome => outcome.LostAmount);
        if (earned.Count > 0) lines.Add($"Earned {FormatAmounts(earned)} average per eligible crew member.");
        if (lost.Count > 0) lines.Add($"Lost {FormatAmounts(lost)} of unbanked points on average per eligible crew member.");
        if (expeditionEvent.GrantedUpgrade is { } upgrade)
            lines.Add($"Salvaged {upgrade.Name} ({upgrade.Describe()}).");
        if (!string.IsNullOrWhiteSpace(expeditionEvent.TransitionedToRoute))
            lines.Add($"Route shifted to {expeditionEvent.TransitionedToRoute}.");
        if (expeditionEvent.ShipContext is { } ship)
        {
            var changes = new List<string>();
            if (ship.HullAfter != ship.HullBefore)
                changes.Add($"hull {FormatDelta(ship.HullAfter - ship.HullBefore)} ({ship.HullAfter}/{ship.HullMaximum})");
            if (ship.SuppliesAfter != ship.SuppliesBefore)
                changes.Add($"supplies {FormatDelta(ship.SuppliesAfter - ship.SuppliesBefore)} ({ship.SuppliesAfter}/100)");
            if (changes.Count > 0) lines.Add($"Ship: {string.Join(", ", changes)}.");
        }
        return $"{expeditionEvent.Title}: {string.Join(" ", lines)}";
    }

    public static string BuildTtsOutcomeMessage(StarshipExpeditionEventSnapshot expeditionEvent)
    {
        var lines = new List<string>
        {
            expeditionEvent.OutcomeResult switch
            {
                OutcomeCriticalSuccess => $"{expeditionEvent.Title} was a critical success.",
                OutcomeSuccess => $"{expeditionEvent.Title} succeeded.",
                OutcomePartialSuccess => $"{expeditionEvent.Title} was a partial success.",
                OutcomeNeutral => $"{expeditionEvent.Title} ended neutrally.",
                OutcomeFailure => $"{expeditionEvent.Title} failed.",
                OutcomeCriticalFailure => $"{expeditionEvent.Title} was a critical failure.",
                OutcomePassed => $"The crew passed on {expeditionEvent.Title}. No reward or loss.",
                _ => $"{expeditionEvent.Title} is complete."
            }
        };
        if (IsPositiveOutcome(expeditionEvent.OutcomeResult) && !string.IsNullOrWhiteSpace(expeditionEvent.OutcomeRarity))
            lines.Add($"The find was {expeditionEvent.OutcomeRarity}.");
        if (StarshipCrewRoles.BuildTtsEffectMessage(expeditionEvent) is { Length: > 0 } roleEffects)
            lines.Add(roleEffects);
        var earned = AverageByPointType(expeditionEvent.RewardOutcomes, outcome => outcome.EarnedAmount);
        var lost = AverageByPointType(expeditionEvent.RewardOutcomes, outcome => outcome.LostAmount);
        if (earned.Count > 0) lines.Add($"Average reward per eligible crew member: {FormatSpokenAmounts(earned)}.");
        if (lost.Count > 0) lines.Add($"Average loss per eligible crew member: {FormatSpokenAmounts(lost)}.");
        if (expeditionEvent.GrantedUpgrade is { } upgrade)
            lines.Add($"The crew salvaged {upgrade.Name}.");
        if (expeditionEvent.ShipContext is { } ship)
        {
            var hull = ship.HullAfter - ship.HullBefore;
            var supplies = ship.SuppliesAfter - ship.SuppliesBefore;
            if (hull != 0) lines.Add($"The ship {(hull > 0 ? "gained" : "lost")} {Math.Abs(hull)} hull.");
            if (supplies != 0) lines.Add($"The ship {(supplies > 0 ? "gained" : "lost")} {Math.Abs(supplies)} supplies.");
        }
        return string.Join(" ", lines);
    }

    public static string BuildTtsVoteMessage(StarshipExpeditionEventSnapshot expeditionEvent)
    {
        var options = string.Join(" ", expeditionEvent.Choices.Select((choice, index) => $"Option {index + 1}: {choice.Label}."));
        return $"{expeditionEvent.Title}. Crew voting is open. {options}".Trim();
    }

    public static string BuildTtsVoyageMessage(StarshipExpeditionSnapshot snapshot)
    {
        var result = snapshot.ReturnReason == "HullDepleted" ? "returned early because the hull was depleted" :
            snapshot.ReturnReason == "ShortcutHome" ? "returned early through a shortcut home" :
            snapshot.VoyageOutcome == "Triumphant" ? "returned in triumph" :
            snapshot.VoyageOutcome == "LimpingHome" ? "limped home safely" :
            snapshot.Status == StarshipExpeditionStatus.Returned ? "is complete" : "was aborted";
        var lines = new List<string> { $"The voyage {result}. {snapshot.Crew.Count} crew members were aboard." };
        var banked = AverageBanked(snapshot);
        if (banked.Count > 0)
            lines.Add($"Average banked reward per crew member: {FormatSpokenAmounts(banked)}.");
        if (snapshot.BankedPayouts.Any(payout => !payout.IsPaid))
            lines.Add("Some crew rewards are still being banked.");
        return string.Join(" ", lines);
    }

    /// <summary>A captain's sign-off for the end of a voyage that thanks everyone holding a crew role.</summary>
    public static string BuildTtsCrewSignOff(StarshipExpeditionSnapshot snapshot)
    {
        string NameOf(string userId) => ToSpokenName(StarshipCrewRoles.GetDisplayName(snapshot, userId));

        var officers = StarshipCrewRoles.AvailableRoles(snapshot)
            .Select(roleId => (RoleId: roleId, Holder: StarshipCrewRoles.GetHolder(snapshot, roleId)))
            .Where(item => item.Holder != null)
            .Select(item => (item.RoleId, item.Holder!.UserId, RoleName: snapshot.CrewRoles!.Rules.GetName(item.RoleId)))
            .ToList();
        var captain = officers.FirstOrDefault(item => item.RoleId == StarshipCrewRoleIds.Captain);
        var ship = string.IsNullOrWhiteSpace(snapshot.Ship?.Name) ? "the ship" : $"the {snapshot.Ship.Name}";

        var lines = new List<string>
        {
            captain.UserId == null ? $"This is {ship}." : $"This is your {captain.RoleName}, {NameOf(captain.UserId)}, speaking from {ship}.",
            snapshot switch
            {
                { ReturnReason: "HullDepleted" } => "Our hull gave out, so we had to turn back early.",
                { ReturnReason: "ShortcutHome" } => "We found a shortcut and made it home early.",
                { VoyageOutcome: "Triumphant" } => "We made it home in triumph!",
                { VoyageOutcome: "LimpingHome" } => "We limped home, but we made it.",
                { Status: StarshipExpeditionStatus.Returned } => "We made it home safely.",
                _ => "Our voyage was cut short."
            }
        };

        var otherOfficers = officers.Where(item => item.RoleId != StarshipCrewRoleIds.Captain).ToList();
        if (otherOfficers.Count > 0)
            lines.Add($"Thank you to our {JoinSpoken(otherOfficers.Select(item => $"{item.RoleName} {NameOf(item.UserId)}"))}.");

        var banked = AverageBanked(snapshot);
        if (banked.Count > 0) lines.Add($"The average haul was {JoinSpoken(banked.Select(item => $"{RoundForSpeech(item.Value)} {item.Key.PointTypeName}"))}.");
        if (snapshot.BankedPayouts.Any(payout => !payout.IsPaid)) lines.Add("Some rewards are still on their way.");
        lines.Add("Until next time!");
        return string.Join(" ", lines);
    }

    private static Dictionary<(Guid PointTypeId, string PointTypeName), decimal> AverageBanked(StarshipExpeditionSnapshot snapshot) =>
        snapshot.BankedPayouts.Where(payout => payout.IsPaid).GroupBy(payout => (payout.PointTypeId, payout.PointTypeName))
            .ToDictionary(group => group.Key, group => group.Sum(payout => (decimal)payout.Amount) /
                group.Select(payout => payout.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count());

    private static string RoundForSpeech(decimal amount) => amount switch
    {
        >= 999_500_000 => $"about {(amount / 1_000_000_000).ToString("0.#", CultureInfo.CurrentCulture)} billion",
        >= 10_000_000 => $"about {(amount / 1_000_000).ToString("0", CultureInfo.CurrentCulture)} million",
        >= 1_000_000 => $"about {(amount / 1_000_000).ToString("0.#", CultureInfo.CurrentCulture)} million",
        _ => Math.Round(amount, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.CurrentCulture)
    };

    private static string ToSpokenName(string name) =>
        string.Join(' ', name.Split('_', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string JoinSpoken(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count < 2 ? string.Concat(list) : $"{string.Join(", ", list[..^1])} and {list[^1]}";
    }

    private static string FormatSpokenAmounts(IReadOnlyDictionary<(Guid PointTypeId, string PointTypeName), decimal> amounts) =>
        string.Join(" and ", amounts.Select(item => $"{Math.Round(item.Value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.CurrentCulture)} {item.Key.PointTypeName}"));

    private static string FormatDelta(int value) => value.ToString("+#;-#;0", CultureInfo.InvariantCulture);

    public static string BuildCruisingStatusMessage(DateTimeOffset? nextEventAtUtc, DateTimeOffset now)
    {
        if (nextEventAtUtc == null) return "The ship is now cruising.";
        var minutes = Math.Max(0, (int)Math.Ceiling((nextEventAtUtc.Value - now).TotalMinutes));
        var estimate = minutes == 0 ? "less than a minute" : $"about {minutes} minute{(minutes == 1 ? string.Empty : "s")}";
        return $"The ship is now cruising. Next event in {estimate}.";
    }

    public static IReadOnlyList<string> BuildVoyageLines(StarshipExpeditionSnapshot snapshot)
    {
        var result = snapshot.ReturnReason == "HullDepleted" ? "returned early (hull depleted)" :
            snapshot.ReturnReason == "ShortcutHome" ? "returned early (shortcut home)" :
            snapshot.VoyageOutcome == "Triumphant" ? "completed (triumphant return)" :
            snapshot.VoyageOutcome == "LimpingHome" ? "completed (limping home)" :
            snapshot.Status == StarshipExpeditionStatus.Returned ? "completed" : "aborted";
        var succeeded = snapshot.CompletedEvents.Count(item => IsPositiveOutcome(item.OutcomeResult));
        var failed = snapshot.CompletedEvents.Count(item => IsNegativeOutcome(item.OutcomeResult));
        var lines = new List<string>
        {
            $"Voyage {result}: {snapshot.CompletedEvents.Count} events, {succeeded} successful, {failed} failed, {snapshot.Crew.Count} crew."
        };

        var outcomes = snapshot.CompletedEvents.SelectMany(item => item.RewardOutcomes).ToList();
        var earned = AverageByPointType(outcomes, outcome => outcome.EarnedAmount);
        var lost = AverageByPointType(outcomes, outcome => outcome.LostAmount);
        var banked = snapshot.BankedPayouts
            .GroupBy(payout => (payout.PointTypeId, payout.PointTypeName))
            .ToDictionary(group => group.Key, group => group.Sum(payout => (decimal)payout.Amount) /
                group.Select(payout => payout.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        if (earned.Count > 0) lines.Add($"Earned {FormatAmounts(earned)} average per eligible crew member.");
        if (lost.Count > 0) lines.Add($"Lost {FormatAmounts(lost)} on average per eligible crew member to failed risks.");
        if (banked.Count > 0) lines.Add($"Banked {FormatAmounts(banked)} average per banked crew member.");
        return lines;
    }

    private static Dictionary<(Guid PointTypeId, string PointTypeName), decimal> AverageByPointType(
        IEnumerable<StarshipRewardOutcomeSnapshot> outcomes,
        Func<StarshipRewardOutcomeSnapshot, long> selector) =>
        outcomes.GroupBy(outcome => (outcome.PointTypeId, outcome.PointTypeName))
            .Select(group => (group.Key, Average: group.Sum(outcome => (decimal)selector(outcome)) /
                group.Select(outcome => outcome.UserId).Distinct(StringComparer.OrdinalIgnoreCase).Count()))
            .Where(item => item.Average > 0)
            .ToDictionary(item => item.Key, item => item.Average);

    private static string FormatAmounts(IReadOnlyDictionary<(Guid PointTypeId, string PointTypeName), decimal> amounts) =>
        string.Join(", ", amounts.Select(item => $"{Math.Round(item.Value, MidpointRounding.AwayFromZero).ToString("#,##0", CultureInfo.CurrentCulture)} {item.Key.PointTypeName}"));
}
