namespace PenguinTwitchBot.Bot.Commands.Games.Starship;

public static class StarshipCrewRoleIds
{
    public const string Captain = "captain";
    public const string Navigator = "navigator";
    public const string Engineer = "engineer";
    public const string Quartermaster = "quartermaster";
    public const string ScienceOfficer = "scienceOfficer";

    public static IReadOnlyList<string> All { get; } = [Captain, Navigator, Engineer, Quartermaster, ScienceOfficer];

    public static bool RequiresShipSystems(string roleId) =>
        string.Equals(roleId, Engineer, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleId, Quartermaster, StringComparison.OrdinalIgnoreCase);

    public static string? Canonicalize(string? roleId) =>
        All.FirstOrDefault(id => string.Equals(id, roleId?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string DefaultName(string roleId) => roleId switch
    {
        Captain => "Captain",
        Navigator => "Navigator",
        Engineer => "Engineer",
        Quartermaster => "Quartermaster",
        ScienceOfficer => "Science Officer",
        _ => roleId
    };
}

public sealed class StarshipCrewRoleSettings
{
    public const int MaximumNameLength = 24;
    public const int MaximumShortTagLength = 4;

    public bool Enabled { get; set; }
    public Dictionary<string, string> RoleNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> RoleShortTags { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> DisabledRoles { get; set; } = [];
    public int VotersPerRole { get; set; } = 2;
    public int MissedEventsBeforeHandoff { get; set; } = 2;
    public int NavigatorSuccessBonusPercent { get; set; } = 3;
    public int EngineerHullDamageReductionPercent { get; set; } = 20;
    public int QuartermasterTravelSuppliesDiscount { get; set; } = 3;
    public int ScienceOfficerTopTierWeightBonusPercent { get; set; } = 15;
    public bool EndOfVoyageBonusEnabled { get; set; }
    public Guid EndOfVoyageBonusPointTypeId { get; set; }
    public int EndOfVoyageBonusAmount { get; set; }

    public string GetName(string roleId) =>
        RoleNames.TryGetValue(roleId, out var name) && !string.IsNullOrWhiteSpace(name) ? name.Trim() : StarshipCrewRoleIds.DefaultName(roleId);

    public string GetShortTag(string roleId)
    {
        if (RoleShortTags.TryGetValue(roleId, out var tag) && !string.IsNullOrWhiteSpace(tag)) return tag.Trim().ToUpperInvariant();
        var letters = new string(GetName(roleId).Where(char.IsLetterOrDigit).ToArray());
        return (letters.Length > 3 ? letters[..3] : letters).ToUpperInvariant();
    }

    public bool IsRoleEnabled(string roleId) =>
        !DisabledRoles.Contains(roleId, StringComparer.OrdinalIgnoreCase);

    public static StarshipCrewRoleSettings NormalizeAndValidate(StarshipCrewRoleSettings? settings)
    {
        settings ??= new StarshipCrewRoleSettings();
        settings.RoleNames = NormalizeText(settings.RoleNames, MaximumNameLength, "Role name");
        settings.RoleShortTags = NormalizeText(settings.RoleShortTags, MaximumShortTagLength, "Role tag");
        var names = StarshipCrewRoleIds.All.Select(settings.GetName).ToList();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
            throw new ArgumentException("Crew role names must be unique.");

        settings.DisabledRoles = (settings.DisabledRoles ?? [])
            .Select(StarshipCrewRoleIds.Canonicalize)
            .Where(id => id != null)
            .Select(id => id!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (settings.Enabled && settings.DisabledRoles.Count == StarshipCrewRoleIds.All.Count)
            throw new ArgumentException("At least one crew role must stay enabled.");

        RequireRange(settings.VotersPerRole, 1, 10, "Voters per role");
        RequireRange(settings.MissedEventsBeforeHandoff, 1, 10, "Missed events before handoff");
        RequireRange(settings.NavigatorSuccessBonusPercent, 0, 20, "Navigator success bonus");
        RequireRange(settings.EngineerHullDamageReductionPercent, 0, 75, "Engineer hull damage reduction");
        RequireRange(settings.QuartermasterTravelSuppliesDiscount, 0, 20, "Quartermaster travel discount");
        RequireRange(settings.ScienceOfficerTopTierWeightBonusPercent, 0, 100, "Science Officer top-tier bonus");
        RequireRange(settings.EndOfVoyageBonusAmount, 0, 10_000, "End-of-voyage bonus");
        if (settings.EndOfVoyageBonusEnabled && settings.EndOfVoyageBonusPointTypeId == Guid.Empty)
            throw new ArgumentException("Choose a point type for the end-of-voyage role bonus.");
        return settings;
    }

    private static Dictionary<string, string> NormalizeText(Dictionary<string, string>? values, int maximumLength, string label)
    {
        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in values ?? [])
        {
            var roleId = StarshipCrewRoleIds.Canonicalize(key) ?? throw new ArgumentException($"Unknown crew role '{key}'.");
            var text = value?.Trim() ?? string.Empty;
            if (text.Length == 0) continue;
            if (text.Length > maximumLength)
                throw new ArgumentException($"{label} for {StarshipCrewRoleIds.DefaultName(roleId)} must be {maximumLength} characters or fewer.");
            normalized[roleId] = text;
        }
        return normalized;
    }

    private static void RequireRange(int value, int minimum, int maximum, string label)
    {
        if (value < minimum || value > maximum)
            throw new ArgumentOutOfRangeException(label, $"{label} must be between {minimum} and {maximum}.");
    }
}

public sealed class StarshipCrewRolesSnapshot
{
    public StarshipCrewRoleSettings Rules { get; init; } = new();
    public string EndOfVoyageBonusPointTypeName { get; init; } = string.Empty;
    public List<StarshipCrewRoleAssignment> Assignments { get; init; } = [];
    public List<string> HeldVacantRoles { get; init; } = [];
    public bool InitialAssignmentDone { get; set; }
    public int NextTravelSuppliesDiscount { get; set; }
    public bool EndOfVoyageBonusPaid { get; set; }
}

public sealed class StarshipCrewRoleAssignment
{
    public string RoleId { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public int AssignedAtSequence { get; init; }
    public int ConsecutiveMissedEvents { get; set; }
    public int? EndedAtSequence { get; set; }
    public bool ManuallyAssigned { get; init; }
}

public static class StarshipCrewRoleChangeKinds
{
    public const string Assigned = "Assigned";
    public const string Handoff = "Handoff";
    public const string MovedUp = "MovedUp";
    public const string Vacated = "Vacated";
    public const string ManualAssigned = "ManualAssigned";
    public const string ManualCleared = "ManualCleared";
}

public sealed class StarshipCrewRoleChangeSnapshot
{
    public string Kind { get; init; } = string.Empty;
    public string RoleId { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string PreviousUserId { get; init; } = string.Empty;
    public string PreviousDisplayName { get; init; } = string.Empty;
}

public sealed class StarshipCrewRoleEffectSnapshot
{
    public string RoleId { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public bool Applied { get; init; }
    public bool Mattered { get; init; }
    public string Summary { get; init; } = string.Empty;
}
