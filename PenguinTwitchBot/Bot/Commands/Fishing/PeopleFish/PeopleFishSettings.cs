using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;

public static class PeopleFishRoles
{
    public const string Moderator = "moderator";
    public const string Vip = "vip";
    public const string Subscriber = "subscriber";

    public static readonly IReadOnlyList<string> All = [Moderator, Vip, Subscriber];

    public static bool IsKnown(string? role) => role != null && All.Contains(role);
}

public sealed class PeopleFishRoleSettings
{
    public bool Enabled { get; set; } = true;
    public FishRarity Rarity { get; set; } = FishRarity.Epic;
    public string Category { get; set; } = "Mods & VIPs";
    public int SharePercent { get; set; } = 25;
    public int BaseGold { get; set; } = 175;
    public double BaseWeight { get; set; } = 180;
    // 0 includes everyone with the role.
    public int SeenWithinDays { get; set; }

    public static PeopleFishRoleSettings DefaultFor(string role) => role switch
    {
        PeopleFishRoles.Moderator => new() { Rarity = FishRarity.Mythical, BaseGold = 1150 },
        PeopleFishRoles.Vip => new() { Rarity = FishRarity.Legendary, BaseGold = 600, SeenWithinDays = 30 },
        _ => new() { Rarity = FishRarity.Epic, Category = "Subscribers", BaseGold = 175, SeenWithinDays = 30 },
    };
}

public sealed class PeopleFishSettings
{
    public int Version { get; set; } = 1;
    public bool Enabled { get; set; }
    // Highest first; someone with several roles becomes one fish using the first enabled role they qualify for.
    public List<string> RolePriority { get; set; } = [.. PeopleFishRoles.All];
    public Dictionary<string, PeopleFishRoleSettings> Roles { get; set; } = PeopleFishRoles.All.ToDictionary(role => role, PeopleFishRoleSettings.DefaultFor);
    public List<string> OptedOut { get; set; } = [];
    public int AvatarRefreshHours { get; set; } = 24;

    public PeopleFishRoleSettings RoleSettings(string role) =>
        Roles.TryGetValue(role, out var settings) ? settings : PeopleFishRoleSettings.DefaultFor(role);
}
