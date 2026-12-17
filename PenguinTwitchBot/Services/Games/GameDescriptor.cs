using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Services.GameSettings;
using PenguinTwitchBot.Services.GameSettings.Providers;

namespace PenguinTwitchBot.Services.Games;

public enum GameKind
{
    Overlay,
    Chat
}

public sealed record GameDescriptor(
    string Id,
    string Title,
    GameKind Kind,
    string Route,
    string DefaultCommandName,
    string FeatureKey,
    string Icon,
    string Color,
    string Description,
    string? DisplayCommand = null,
    IReadOnlyList<string>? AdditionalCommandNames = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? OutcomeEventsByCommand = null,
    string? HelpTopic = null,
    string? TriggerGroupTitle = null,
    Type? SettingsProviderType = null)
{
    public IReadOnlyList<string> CommandNames =>
        [DefaultCommandName, .. AdditionalCommandNames ?? []];

    public IReadOnlyList<string> OutcomeEventTypes =>
        (OutcomeEventsByCommand?.Values ?? []).SelectMany(events => events).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public string CommandLabel => DisplayCommand ?? $"!{DefaultCommandName}";

    public string SettingsHref => Route;

    public IReadOnlyList<string> GetOutcomeEvents(string commandName) =>
        OutcomeEventsByCommand != null && OutcomeEventsByCommand.TryGetValue(commandName, out var events)
            ? events
            : [];
}

public static class GameDescriptorRegistry
{
    private static readonly IReadOnlyList<GameDescriptor> Games =
    [
        Create("parachute", "Parachute Drop", GameKind.Overlay, "/games/parachute", "drop", FeatureKeys.DropGames,
            "Paragliding", "Primary", "Drop through hazards and land for a prize."),
        Create("plinko", "Plinko Bounce", GameKind.Overlay, "/games/plinko", "plinko", FeatureKeys.DropGames,
            "Grain", "Secondary", "Drop a puck through the prize board."),
        Create("balloon", "Balloon Ascent", GameKind.Overlay, "/games/balloon", "balloon", FeatureKeys.DropGames,
            "Air", "Info", "Guide a balloon upward through hazards."),
        Create("curling", "Curling / Shuffleboard", GameKind.Overlay, "/games/curling", "curl", FeatureKeys.DropGames,
            "SportsHockey", "Primary", "Slide stones toward the target."),
        Create("golf", "Golf (Chip & Putt)", GameKind.Overlay, "/games/golf", "golf", FeatureKeys.DropGames,
            "GolfCourse", "Success", "Chip a shot onto the green."),
        Create("racing", "Racing", GameKind.Overlay, "/games/racing", "race", FeatureKeys.DropGames,
            "DirectionsCar", "Warning", "Race or enter a destruction derby.", additionalCommands: ["timetrial"], triggerGroupTitle: "Racing & Destruction Derby"),
        Create("platform", "Platforms Roulette", GameKind.Overlay, "/games/platform", "platform", FeatureKeys.DropGames,
            "ViewColumn", "Secondary", "Hop on a pad and hope yours is the last one standing.", helpTopic: "platform-game"),
        Create("starship", "Starship Expedition", GameKind.Overlay, "/games/starship", "starship", FeatureKeys.DropGames,
            "RocketLaunch", "Tertiary", "Take the crew on a branching space voyage.", displayCommand: "!expedition"),
        Create("ufoclaw", "UFO Claw", GameKind.Overlay, "/games/ufoclaw", "joinclaw", FeatureKeys.DropGames,
            "PrecisionManufacturing", "Info", "Configure the claw machine and prize queue.", displayCommand: "!claw", helpTopic: "ufoclaw"),
        Create("wheelspin", "Wheel Spin", GameKind.Overlay, "/wheelspin", "spinwheel", FeatureKeys.WheeledGame,
            "Casino", "Success", "Configure the prize wheel and spin automations.", helpTopic: "wheelspin"),
        Create("fishing", "Fishing", GameKind.Overlay, "/fishing/admin", "fish", FeatureKeys.Fishing,
            "Phishing", "Info", "Manage fish species, shop gear, catch rewards, frenzies, and blitz tournaments.", additionalCommands: ["fishstats", "fishgear", "fishrepair", "fishdex", "fishfrenzy", "fishtourney"], helpTopic: "fishing-admin"),
        Create("defuse", "Defuse", GameKind.Chat, "/games/chat-settings?game=defuse", "defuse", FeatureKeys.Defuse,
            "Warning", "Error", "Choose a wire and try to defuse the bomb.", helpTopic: "game-settings", triggerGroupTitle: "Bomb Defuse", settingsProviderType: typeof(DefuseSettingsProvider)),
        Create("heist", "Heist", GameKind.Chat, "/games/chat-settings?game=heist", "heist", FeatureKeys.Heist,
            "AccountBalance", "Warning", "Join a team heist and try to escape with the loot.", helpTopic: "game-settings", triggerGroupTitle: "Bank Heist", settingsProviderType: typeof(HeistSettingsProvider)),
        Create("gamble", "Gamble", GameKind.Chat, "/games/chat-settings?game=gamble", "gamble", FeatureKeys.Gamble,
            "Casino", "Secondary", "Roll for points and build toward the jackpot.", helpTopic: "game-settings", settingsProviderType: typeof(GambleSettingsProvider)),
        Create("slots", "Slots", GameKind.Chat, "/games/chat-settings?game=slots", "slot", FeatureKeys.Slots,
            "ViewWeek", "Info", "Spin the slots for a point payout.", helpTopic: "game-settings", settingsProviderType: typeof(SlotsSettingsProvider)),
        Create("roulette", "Roulette", GameKind.Chat, "/games/chat-settings?game=roulette", "roulette", FeatureKeys.Roulette,
            "Autorenew", "Error", "Risk points in a high-stakes roulette game.", helpTopic: "game-settings", settingsProviderType: typeof(RouletteSettingsProvider)),
        Create("ffa", "FFA", GameKind.Chat, "/games/chat-settings?game=ffa", "ffa", FeatureKeys.FFA,
            "EmojiEvents", "Success", "Join a free-for-all and try to be the last viewer standing.", helpTopic: "game-settings", settingsProviderType: typeof(FFASettingsProvider)),
        Create("duelgame", "Duel", GameKind.Chat, "/games/chat-settings?game=duelgame", "duel", FeatureKeys.DuelGame,
            "SportsEsports", "Warning", "Challenge another viewer to a point wager.", additionalCommands: ["accept", "deny"], helpTopic: "game-settings", settingsProviderType: typeof(DuelGameSettingsProvider)),
        Create("roll", "Dice Roll", GameKind.Chat, "/games/chat-settings?game=roll", "roll", FeatureKeys.Roll,
            "Casino", "Warning", "Roll two dice for a chance to win points.", additionalCommands: ["dice"], helpTopic: "game-settings", settingsProviderType: typeof(RollSettingsProvider)),
        Create("steal", "Steal", GameKind.Chat, "/games/chat-settings?game=steal", "steal", FeatureKeys.Steal,
            "Paid", "Warning", "Attempt to steal points from another viewer.", helpTopic: "game-settings", settingsProviderType: typeof(StealSettingsProvider)),
        Create("first", "First", GameKind.Chat, "/games/chat-settings?game=first", "first", FeatureKeys.First,
            "LooksOne", "Success", "Be among the first viewers to claim a stream reward.", additionalCommands: ["resetfirst"], helpTopic: "game-settings", settingsProviderType: typeof(FirstSettingsProvider))
    ];

    public static IReadOnlyList<GameDescriptor> All => Games;

    public static GameDescriptor? FindById(string? id) =>
        Games.FirstOrDefault(game => string.Equals(game.Id, id, StringComparison.OrdinalIgnoreCase));

    public static GameDescriptor? FindByCommandName(string? commandName) =>
        Games.FirstOrDefault(game => game.CommandNames.Contains(commandName ?? string.Empty, StringComparer.OrdinalIgnoreCase));

    private static GameDescriptor Create(
        string id,
        string title,
        GameKind kind,
        string route,
        string commandName,
        string featureKey,
        string icon,
        string color,
        string description,
        IReadOnlyList<string>? additionalCommands = null,
        string? displayCommand = null,
        string? helpTopic = null,
        string? triggerGroupTitle = null,
        Type? settingsProviderType = null)
    {
        var commandNames = new[] { commandName }.Concat(additionalCommands ?? []).Distinct(StringComparer.OrdinalIgnoreCase);
        var outcomesByCommand = commandNames.ToDictionary(
            name => name,
            name => (IReadOnlyList<string>)TriggerCatalog.AllTriggers
                .Where(trigger => trigger.Type == TriggerTypes.DefaultCommand &&
                    string.Equals(trigger.DefaultCommandName, name, StringComparison.OrdinalIgnoreCase))
                .Select(trigger => trigger.DefaultCommandEventType)
                .Where(eventType => !string.IsNullOrWhiteSpace(eventType))
                .Select(eventType => eventType!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            StringComparer.OrdinalIgnoreCase);

        return new GameDescriptor(id, title, kind, route, commandName, featureKey, icon, color, description,
            displayCommand, additionalCommands, outcomesByCommand, helpTopic, triggerGroupTitle, settingsProviderType);
    }
}