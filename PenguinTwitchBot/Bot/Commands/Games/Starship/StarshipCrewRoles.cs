namespace PenguinTwitchBot.Bot.Commands.Games.Starship;

public static class StarshipCrewRoles
{
    private static readonly StringComparer Ids = StringComparer.OrdinalIgnoreCase;

    public static StarshipCrewRolesSnapshot? Create(StarshipCrewRoleSettings settings, string endOfVoyageBonusPointTypeName)
    {
        if (!settings.Enabled) return null;
        var rules = StarshipCrewRoleSettings.NormalizeAndValidate(new StarshipCrewRoleSettings
        {
            Enabled = true,
            RoleNames = new(settings.RoleNames, Ids),
            RoleShortTags = new(settings.RoleShortTags, Ids),
            DisabledRoles = [.. settings.DisabledRoles],
            VotersPerRole = settings.VotersPerRole,
            MissedEventsBeforeHandoff = settings.MissedEventsBeforeHandoff,
            NavigatorSuccessBonusPercent = settings.NavigatorSuccessBonusPercent,
            EngineerHullDamageReductionPercent = settings.EngineerHullDamageReductionPercent,
            QuartermasterTravelSuppliesDiscount = settings.QuartermasterTravelSuppliesDiscount,
            ScienceOfficerTopTierWeightBonusPercent = settings.ScienceOfficerTopTierWeightBonusPercent,
            EndOfVoyageBonusEnabled = settings.EndOfVoyageBonusEnabled,
            EndOfVoyageBonusPointTypeId = settings.EndOfVoyageBonusPointTypeId,
            EndOfVoyageBonusAmount = settings.EndOfVoyageBonusAmount
        });
        return new StarshipCrewRolesSnapshot { Rules = rules, EndOfVoyageBonusPointTypeName = endOfVoyageBonusPointTypeName };
    }

    public static bool IsAvailable(StarshipExpeditionSnapshot snapshot, string roleId) =>
        snapshot.CrewRoles is { } roles &&
        roles.Rules.IsRoleEnabled(roleId) &&
        (!StarshipCrewRoleIds.RequiresShipSystems(roleId) || snapshot.ShipSystems is { IntegrationEnabled: true });

    public static IReadOnlyList<string> AvailableRoles(StarshipExpeditionSnapshot snapshot) =>
        StarshipCrewRoleIds.All.Where(roleId => IsAvailable(snapshot, roleId)).ToList();

    public static StarshipCrewRoleAssignment? GetHolder(StarshipExpeditionSnapshot snapshot, string roleId) =>
        snapshot.CrewRoles?.Assignments.FirstOrDefault(item => item.EndedAtSequence == null && Ids.Equals(item.RoleId, roleId));

    public static string? GetRoleId(StarshipExpeditionSnapshot snapshot, string userId) =>
        snapshot.CrewRoles?.Assignments.FirstOrDefault(item => item.EndedAtSequence == null && Ids.Equals(item.UserId, userId))?.RoleId;

    public static string? ResolveRoleId(StarshipExpeditionSnapshot snapshot, string? roleText)
    {
        if (snapshot.CrewRoles is not { } roles || string.IsNullOrWhiteSpace(roleText)) return null;
        var text = roleText.Trim();
        return StarshipCrewRoleIds.Canonicalize(text) ??
            StarshipCrewRoleIds.All.FirstOrDefault(roleId =>
                Ids.Equals(roles.Rules.GetName(roleId), text) ||
                Ids.Equals(roles.Rules.GetName(roleId).Replace(" ", string.Empty), text.Replace(" ", string.Empty)) ||
                Ids.Equals(roles.Rules.GetShortTag(roleId), text));
    }

    public static string FormatName(StarshipExpeditionSnapshot snapshot, string userId, string displayName) =>
        snapshot.CrewRoles is { } roles && GetRoleId(snapshot, userId) is { } roleId
            ? $"{roles.Rules.GetName(roleId)} {displayName}"
            : displayName;

    public static string GetDisplayName(StarshipExpeditionSnapshot snapshot, string userId) =>
        snapshot.Crew.FirstOrDefault(member => Ids.Equals(member.UserId, userId))?.DisplayName ?? userId;

    public static void RecordStepVoters(StarshipExpeditionEventSnapshot expeditionEvent)
    {
        foreach (var vote in expeditionEvent.Votes)
        {
            if (!expeditionEvent.RoleVoterUserIds.Contains(vote.UserId, Ids))
                expeditionEvent.RoleVoterUserIds.Add(vote.UserId);
        }
    }

    public static void ApplyStepModifiers(StarshipExpeditionSnapshot snapshot, StarshipExpeditionEventSnapshot expeditionEvent)
    {
        if (snapshot.CrewRoles is not { } roles) return;
        var rules = roles.Rules;
        expeditionEvent.RoleSuccessModifierPercent = HolderVoted(snapshot, expeditionEvent, StarshipCrewRoleIds.Navigator) ? rules.NavigatorSuccessBonusPercent : 0;
        expeditionEvent.RoleHullDamageReductionPercent = HolderVoted(snapshot, expeditionEvent, StarshipCrewRoleIds.Engineer) ? rules.EngineerHullDamageReductionPercent : 0;
        // A scan has already shown the crew this tier, so later votes must not re-weight the roll.
        if (string.IsNullOrEmpty(expeditionEvent.RevealedRarity))
            expeditionEvent.RoleTopTierWeightBonusPercent = HolderVoted(snapshot, expeditionEvent, StarshipCrewRoleIds.ScienceOfficer) ? rules.ScienceOfficerTopTierWeightBonusPercent : 0;
    }

    public static string? ChooseCaptainTieBreak(StarshipExpeditionSnapshot snapshot, StarshipExpeditionEventSnapshot expeditionEvent, IReadOnlyList<string> leaders)
    {
        if (!IsAvailable(snapshot, StarshipCrewRoleIds.Captain) || GetHolder(snapshot, StarshipCrewRoleIds.Captain) is not { } captain) return null;
        var vote = expeditionEvent.Votes.FirstOrDefault(item => Ids.Equals(item.UserId, captain.UserId));
        var choiceId = vote == null ? null : leaders.FirstOrDefault(leader => Ids.Equals(leader, vote.ChoiceId));
        if (choiceId != null) expeditionEvent.RoleTieBreakUserId = captain.UserId;
        return choiceId;
    }

    public static int ConsumeTravelDiscount(StarshipExpeditionSnapshot snapshot)
    {
        if (snapshot.CrewRoles is not { } roles) return 0;
        var discount = roles.NextTravelSuppliesDiscount;
        roles.NextTravelSuppliesDiscount = 0;
        return discount;
    }

    public static void CompleteEvent(
        StarshipExpeditionSnapshot snapshot,
        StarshipExpeditionEventSnapshot resolvedEvent,
        IReadOnlySet<string> activeUserIds)
    {
        if (snapshot.CrewRoles is not { } roles) return;
        var rules = roles.Rules;
        var voters = resolvedEvent.RoleVoterUserIds.ToHashSet(Ids);
        resolvedEvent.RoleEffects.AddRange(BuildEffects(snapshot, resolvedEvent, voters));
        roles.NextTravelSuppliesDiscount = HolderVoted(snapshot, resolvedEvent, StarshipCrewRoleIds.Quartermaster)
            ? rules.QuartermasterTravelSuppliesDiscount
            : 0;
        if (voters.Count == 0) return;

        foreach (var member in snapshot.Crew.Where(member => voters.Contains(member.UserId)))
            member.VotedEventCount++;
        if (snapshot.Status == StarshipExpeditionStatus.Returned) return;

        var qualified = voters
            .Where(userId => !snapshot.ActiveCrewRewardsOnly || activeUserIds.Contains(userId))
            .ToHashSet(Ids);
        var changes = new List<StarshipCrewRoleChangeSnapshot>();
        var sequence = resolvedEvent.Sequence;
        var vacated = new List<(string RoleId, string PreviousUserId)>();

        foreach (var assignment in ActiveAssignments(roles).OrderBy(item => Priority(item.RoleId)).ToList())
        {
            if (qualified.Contains(assignment.UserId))
            {
                assignment.ConsecutiveMissedEvents = 0;
                continue;
            }
            assignment.ConsecutiveMissedEvents++;
            if (assignment.ManuallyAssigned || assignment.ConsecutiveMissedEvents < rules.MissedEventsBeforeHandoff) continue;
            assignment.EndedAtSequence = sequence;
            vacated.Add((assignment.RoleId, assignment.UserId));
        }

        var emptied = new List<(string RoleId, string PreviousUserId)>();
        foreach (var (roleId, previousUserId) in vacated)
        {
            if (PickCandidate(snapshot, qualified, sequence, $"role-handoff:{roleId}", ranked: true) is { } successor)
            {
                AddAssignment(roles, roleId, successor, sequence, manual: false);
                changes.Add(Change(snapshot, StarshipCrewRoleChangeKinds.Handoff, roleId, successor, previousUserId));
                continue;
            }

            var mover = ActiveAssignments(roles)
                .Where(item => !item.ManuallyAssigned && Priority(item.RoleId) > Priority(roleId) && qualified.Contains(item.UserId))
                .OrderBy(item => Priority(item.RoleId))
                .FirstOrDefault();
            if (mover != null)
            {
                mover.EndedAtSequence = sequence;
                AddAssignment(roles, roleId, mover.UserId, sequence, manual: false);
                changes.Add(Change(snapshot, StarshipCrewRoleChangeKinds.MovedUp, roleId, mover.UserId, previousUserId));
                emptied.Add((mover.RoleId, string.Empty));
            }
            else
            {
                emptied.Add((roleId, previousUserId));
            }
        }

        var target = Math.Min(AvailableRoles(snapshot).Count, (int)Math.Ceiling(qualified.Count / (double)rules.VotersPerRole));
        foreach (var roleId in AvailableRoles(snapshot))
        {
            if (ActiveAssignments(roles).Count() >= target) break;
            if (GetHolder(snapshot, roleId) != null || roles.HeldVacantRoles.Contains(roleId, Ids)) continue;
            var candidate = PickCandidate(snapshot, qualified, sequence, $"role-assign:{roleId}", ranked: roles.InitialAssignmentDone);
            if (candidate == null) break;
            AddAssignment(roles, roleId, candidate, sequence, manual: false);
            changes.Add(Change(snapshot, StarshipCrewRoleChangeKinds.Assigned, roleId, candidate, string.Empty));
        }

        foreach (var (roleId, previousUserId) in emptied.Where(item => GetHolder(snapshot, item.RoleId) == null))
            changes.Add(Change(snapshot, StarshipCrewRoleChangeKinds.Vacated, roleId, string.Empty, previousUserId));

        roles.InitialAssignmentDone = true;
        resolvedEvent.RoleChanges.AddRange(changes);
    }

    public static IReadOnlyList<string> PayEndOfVoyageBonus(StarshipExpeditionSnapshot snapshot, StarshipExpeditionEventSnapshot lastEvent)
    {
        if (snapshot.CrewRoles is not { } roles || roles.EndOfVoyageBonusPaid) return [];
        var rules = roles.Rules;
        if (!rules.EndOfVoyageBonusEnabled || rules.EndOfVoyageBonusAmount <= 0 || rules.EndOfVoyageBonusPointTypeId == Guid.Empty) return [];
        roles.EndOfVoyageBonusPaid = true;

        var paid = new List<string>();
        foreach (var assignment in ActiveAssignments(roles).OrderBy(item => Priority(item.RoleId)))
        {
            if (!lastEvent.RoleVoterUserIds.Contains(assignment.UserId, Ids)) continue;
            var member = snapshot.Crew.FirstOrDefault(item => Ids.Equals(item.UserId, assignment.UserId));
            if (member == null) continue;
            var balance = member.UnbankedBalances.FirstOrDefault(item => item.PointTypeId == rules.EndOfVoyageBonusPointTypeId);
            if (balance == null)
            {
                balance = new StarshipUnbankedBalanceSnapshot
                {
                    PointTypeId = rules.EndOfVoyageBonusPointTypeId,
                    PointTypeName = roles.EndOfVoyageBonusPointTypeName
                };
                member.UnbankedBalances.Add(balance);
            }
            balance.Amount = StarshipRewardResolver.SumSaturating([balance.Amount, rules.EndOfVoyageBonusAmount]);
            paid.Add(FormatName(snapshot, member.UserId, member.DisplayName));
        }
        return paid;
    }

    public static StarshipCrewRoleChangeSnapshot AssignManually(StarshipExpeditionSnapshot snapshot, string roleId, string userId)
    {
        var roles = RequireRoles(snapshot);
        roleId = StarshipCrewRoleIds.Canonicalize(roleId) ?? throw new InvalidOperationException($"Unknown crew role '{roleId}'.");
        RequireAvailable(snapshot, roleId);
        if (!snapshot.Crew.Any(member => Ids.Equals(member.UserId, userId)))
            throw new InvalidOperationException("That viewer is not part of the crew.");

        var sequence = CurrentSequence(snapshot);
        var previous = GetHolder(snapshot, roleId);
        if (previous != null && Ids.Equals(previous.UserId, userId) && previous.ManuallyAssigned)
            return Change(snapshot, StarshipCrewRoleChangeKinds.ManualAssigned, roleId, userId, userId);
        if (previous != null) previous.EndedAtSequence = sequence;
        foreach (var other in ActiveAssignments(roles).Where(item => Ids.Equals(item.UserId, userId)).ToList())
            other.EndedAtSequence = sequence;
        roles.HeldVacantRoles.RemoveAll(item => Ids.Equals(item, roleId));
        AddAssignment(roles, roleId, userId, sequence, manual: true);
        return Change(snapshot, StarshipCrewRoleChangeKinds.ManualAssigned, roleId, userId, previous?.UserId ?? string.Empty);
    }

    public static StarshipCrewRoleChangeSnapshot ClearManually(StarshipExpeditionSnapshot snapshot, string roleId, bool keepVacant)
    {
        var roles = RequireRoles(snapshot);
        if (StarshipCrewRoleIds.Canonicalize(roleId) is not { } canonical)
            throw new InvalidOperationException($"Unknown crew role '{roleId}'.");
        var previous = GetHolder(snapshot, canonical);
        if (previous != null) previous.EndedAtSequence = CurrentSequence(snapshot);
        roles.HeldVacantRoles.RemoveAll(item => Ids.Equals(item, canonical));
        if (keepVacant) roles.HeldVacantRoles.Add(canonical);
        return Change(snapshot, StarshipCrewRoleChangeKinds.ManualCleared, canonical, string.Empty, previous?.UserId ?? string.Empty);
    }

    public static Dictionary<string, string> BuildVariables(StarshipExpeditionSnapshot snapshot)
    {
        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var roleId in StarshipCrewRoleIds.All)
        {
            var key = char.ToUpperInvariant(roleId[0]) + roleId[1..];
            variables[key] = GetHolder(snapshot, roleId) is { } holder && IsAvailable(snapshot, roleId)
                ? GetDisplayName(snapshot, holder.UserId)
                : string.Empty;
        }
        return variables;
    }

    public static string DescribeEffects(StarshipExpeditionEventSnapshot expeditionEvent) =>
        string.Join(" ", expeditionEvent.RoleEffects
            .Where(effect => effect.Mattered)
            .Select(effect => $"{effect.RoleName} {effect.DisplayName}: {effect.Summary}."));

    public static string DescribeChange(StarshipCrewRoleChangeSnapshot change, StarshipMessageSettings? messages = null)
    {
        var (template, fallback) = change.Kind switch
        {
            StarshipCrewRoleChangeKinds.Assigned => (messages?.RoleAssigned, StarshipMessageSettings.DefaultRoleAssigned),
            StarshipCrewRoleChangeKinds.Handoff => (messages?.RoleHandoff, StarshipMessageSettings.DefaultRoleHandoff),
            StarshipCrewRoleChangeKinds.MovedUp => (messages?.RoleMovedUp, StarshipMessageSettings.DefaultRoleMovedUp),
            StarshipCrewRoleChangeKinds.Vacated => (messages?.RoleVacant, StarshipMessageSettings.DefaultRoleVacant),
            StarshipCrewRoleChangeKinds.ManualAssigned => (messages?.RoleManualAssigned, StarshipMessageSettings.DefaultRoleManualAssigned),
            StarshipCrewRoleChangeKinds.ManualCleared => (messages?.RoleManualCleared, StarshipMessageSettings.DefaultRoleManualCleared),
            _ => (null, string.Empty)
        };
        return StarshipMessageSettings.Format(template, fallback, new Dictionary<string, string>
        {
            ["user"] = change.DisplayName,
            ["role"] = change.RoleName,
            ["previous"] = change.PreviousDisplayName
        });
    }

    public static string BuildTtsChangeMessage(IReadOnlyList<StarshipCrewRoleChangeSnapshot> changes)
    {
        var sentences = changes.Select(change => change.Kind switch
        {
            StarshipCrewRoleChangeKinds.Assigned or StarshipCrewRoleChangeKinds.ManualAssigned =>
                $"{change.DisplayName} is now the {change.RoleName}.",
            StarshipCrewRoleChangeKinds.Handoff => $"{change.DisplayName} takes over from {change.PreviousDisplayName} as {change.RoleName}.",
            StarshipCrewRoleChangeKinds.MovedUp => $"{change.DisplayName} steps up to {change.RoleName}.",
            _ => $"The {change.RoleName} station is empty."
        });
        return string.Join(" ", sentences);
    }

    public static string BuildTtsEffectMessage(StarshipExpeditionEventSnapshot expeditionEvent) =>
        string.Join(" ", expeditionEvent.RoleEffects.Where(effect => effect.Mattered).Select(effect => effect.RoleId switch
        {
            StarshipCrewRoleIds.Captain => $"{effect.RoleName} {effect.DisplayName} broke the tie.",
            StarshipCrewRoleIds.Engineer => $"{effect.RoleName} {effect.DisplayName} reduced the hull damage.",
            _ => string.Empty
        }).Where(sentence => sentence.Length > 0));

    public static string DescribeHolders(StarshipExpeditionSnapshot snapshot)
    {
        if (snapshot.CrewRoles is not { } roles) return string.Empty;
        return string.Join(", ", AvailableRoles(snapshot).Select(roleId =>
            $"{roles.Rules.GetName(roleId)}: {(GetHolder(snapshot, roleId) is { } holder ? GetDisplayName(snapshot, holder.UserId) : "vacant")}"));
    }

    private static IEnumerable<StarshipCrewRoleEffectSnapshot> BuildEffects(
        StarshipExpeditionSnapshot snapshot,
        StarshipExpeditionEventSnapshot resolvedEvent,
        IReadOnlySet<string> voters)
    {
        var rules = snapshot.CrewRoles!.Rules;
        var rolled = resolvedEvent.OutcomeResult is StarshipExpeditionNarrative.OutcomeSuccess
            or StarshipExpeditionNarrative.OutcomeCriticalSuccess or StarshipExpeditionNarrative.OutcomePartialSuccess
            or StarshipExpeditionNarrative.OutcomeFailure or StarshipExpeditionNarrative.OutcomeCriticalFailure;
        var rarityRolled = !string.IsNullOrEmpty(resolvedEvent.OutcomeRarity) || !string.IsNullOrEmpty(resolvedEvent.RevealedRarity);

        foreach (var roleId in AvailableRoles(snapshot))
        {
            var brokeTie = roleId == StarshipCrewRoleIds.Captain && resolvedEvent.RoleTieBreakUserId.Length > 0;
            var userId = brokeTie ? resolvedEvent.RoleTieBreakUserId : GetHolder(snapshot, roleId)?.UserId;
            if (userId == null) continue;
            var applied = voters.Contains(userId);
            var (summary, mattered) = roleId switch
            {
                StarshipCrewRoleIds.Captain => brokeTie ? ("broke the tie", true) : (string.Empty, false),
                StarshipCrewRoleIds.Navigator => ($"+{rules.NavigatorSuccessBonusPercent}% success", rolled && rules.NavigatorSuccessBonusPercent > 0),
                StarshipCrewRoleIds.Engineer => ($"{rules.EngineerHullDamageReductionPercent}% less hull damage", resolvedEvent.RoleHullDamagePrevented),
                StarshipCrewRoleIds.Quartermaster => ($"-{rules.QuartermasterTravelSuppliesDiscount} supplies next leg", snapshot.Status != StarshipExpeditionStatus.Returned && rules.QuartermasterTravelSuppliesDiscount > 0),
                StarshipCrewRoleIds.ScienceOfficer => ($"+{rules.ScienceOfficerTopTierWeightBonusPercent}% top-tier odds", rarityRolled && resolvedEvent.RoleTopTierWeightBonusPercent > 0),
                _ => (string.Empty, false)
            };
            yield return new StarshipCrewRoleEffectSnapshot
            {
                RoleId = roleId,
                RoleName = rules.GetName(roleId),
                UserId = userId,
                DisplayName = GetDisplayName(snapshot, userId),
                Applied = applied,
                Mattered = applied && mattered,
                Summary = summary
            };
        }
    }

    private static bool HolderVoted(StarshipExpeditionSnapshot snapshot, StarshipExpeditionEventSnapshot expeditionEvent, string roleId) =>
        IsAvailable(snapshot, roleId) &&
        GetHolder(snapshot, roleId) is { } holder &&
        (expeditionEvent.RoleVoterUserIds.Contains(holder.UserId, Ids) ||
         expeditionEvent.Votes.Any(vote => Ids.Equals(vote.UserId, holder.UserId)));

    private static string? PickCandidate(StarshipExpeditionSnapshot snapshot, IReadOnlySet<string> qualified, int sequence, string purpose, bool ranked)
    {
        var candidates = qualified
            .Where(userId => GetRoleId(snapshot, userId) == null)
            .Order(StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0) return null;
        if (ranked)
        {
            int Votes(string userId) => snapshot.Crew.FirstOrDefault(member => Ids.Equals(member.UserId, userId))?.VotedEventCount ?? 0;
            var most = candidates.Max(Votes);
            candidates = candidates.Where(userId => Votes(userId) == most).ToList();
        }
        return candidates[StarshipExpeditionStory.StableIndex(snapshot.Seed, sequence, purpose, candidates.Count)];
    }

    private static IEnumerable<StarshipCrewRoleAssignment> ActiveAssignments(StarshipCrewRolesSnapshot roles) =>
        roles.Assignments.Where(item => item.EndedAtSequence == null);

    private static void AddAssignment(StarshipCrewRolesSnapshot roles, string roleId, string userId, int sequence, bool manual) =>
        roles.Assignments.Add(new StarshipCrewRoleAssignment
        {
            RoleId = roleId,
            UserId = userId,
            AssignedAtSequence = sequence,
            ManuallyAssigned = manual
        });

    private static StarshipCrewRoleChangeSnapshot Change(StarshipExpeditionSnapshot snapshot, string kind, string roleId, string userId, string previousUserId) => new()
    {
        Kind = kind,
        RoleId = roleId,
        RoleName = snapshot.CrewRoles!.Rules.GetName(roleId),
        UserId = userId,
        DisplayName = userId.Length == 0 ? string.Empty : GetDisplayName(snapshot, userId),
        PreviousUserId = previousUserId,
        PreviousDisplayName = previousUserId.Length == 0 ? string.Empty : GetDisplayName(snapshot, previousUserId)
    };

    private static int Priority(string roleId)
    {
        for (var index = 0; index < StarshipCrewRoleIds.All.Count; index++)
            if (Ids.Equals(StarshipCrewRoleIds.All[index], roleId)) return index;
        return int.MaxValue;
    }

    private static int CurrentSequence(StarshipExpeditionSnapshot snapshot) =>
        snapshot.CurrentEvent?.Sequence ?? snapshot.NextEventSequence;

    private static StarshipCrewRolesSnapshot RequireRoles(StarshipExpeditionSnapshot snapshot) =>
        snapshot.CrewRoles ?? throw new InvalidOperationException("Crew roles are not enabled for this voyage.");

    private static void RequireAvailable(StarshipExpeditionSnapshot snapshot, string roleId)
    {
        if (!IsAvailable(snapshot, roleId))
            throw new InvalidOperationException("That crew role is not available on this voyage.");
    }
}
