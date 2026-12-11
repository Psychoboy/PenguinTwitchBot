namespace PenguinTwitchBot.Bot.Analytics;

public enum UsageArea
{
    Commands,
    Emotes,
    Games,
    Actions,
    Fishing,
    PageViews,
}

public static class UsageCategories
{
    public const string Command = "Command";
    public const string CommandDenied = "CommandDenied";
    public const string CommandCooldown = "CommandCooldown";
    public const string Reward = "Reward";
    public const string Emote = "Emote";
    public const string Minigame = "Minigame";
    public const string Action = "Action";
    public const string ActionFailure = "ActionFailure";
    public const string SubAction = "SubAction";
    public const string FishingItemUsed = "FishingItemUsed";
    public const string FishingPurchase = "FishingPurchase";
    public const string FishingRepair = "FishingRepair";
    public const string FishingBroken = "FishingBroken";
    public const string PageView = "PageView";

    public static readonly IReadOnlyDictionary<string, UsageArea> AreaByCategory = new Dictionary<string, UsageArea>(StringComparer.Ordinal)
    {
        [Command] = UsageArea.Commands,
        [CommandDenied] = UsageArea.Commands,
        [CommandCooldown] = UsageArea.Commands,
        [Reward] = UsageArea.Commands,
        [Emote] = UsageArea.Emotes,
        [Minigame] = UsageArea.Games,
        [Action] = UsageArea.Actions,
        [ActionFailure] = UsageArea.Actions,
        [SubAction] = UsageArea.Actions,
        [FishingItemUsed] = UsageArea.Fishing,
        [FishingPurchase] = UsageArea.Fishing,
        [FishingRepair] = UsageArea.Fishing,
        [FishingBroken] = UsageArea.Fishing,
        [PageView] = UsageArea.PageViews,
    };
}
