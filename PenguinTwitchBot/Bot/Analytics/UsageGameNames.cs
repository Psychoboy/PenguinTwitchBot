namespace PenguinTwitchBot.Bot.Analytics;

public static class UsageGameNames
{
    private static readonly Dictionary<string, string> ByModule = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ParachuteDrop"] = "Parachute Drop",
        ["parachute"] = "Parachute Drop",
        ["PlinkoDrop"] = "Plinko",
        ["plinko"] = "Plinko",
        ["BalloonAscent"] = "Balloon Ascent",
        ["balloon"] = "Balloon Ascent",
        ["Curling"] = "Curling",
        ["Golf"] = "Golf",
        ["Racing"] = "Racing",
        ["PlatformRoulette"] = "Platforms Roulette",
        ["platform"] = "Platforms Roulette",
        ["StarshipExpedition"] = "Starship Expedition",
        ["starship"] = "Starship Expedition",
        ["Fishing"] = "Fishing",
        ["raffle"] = "Raffle",
        ["UfoClaw"] = "UFO Claw",
        ["Defuse"] = "Defuse",
        ["Duel"] = "Duel",
        ["FFA"] = "Free For All",
        ["Gamble"] = "Gamble",
        ["Heist"] = "Heist",
        ["Roulette"] = "Roulette",
        ["Slots"] = "Slots",
        ["Steal"] = "Steal",
        ["Roll"] = "Roll",
        ["First"] = "First",
    };

    private static readonly HashSet<string> ControlArguments = new(StringComparer.OrdinalIgnoreCase) { "start", "stop", "advance", "go" };

    public static string? Resolve(string? moduleOrGameType) =>
        moduleOrGameType != null && ByModule.TryGetValue(moduleOrGameType, out var name) ? name : null;

    public static bool IsControlArgument(string? argument) => argument != null && ControlArguments.Contains(argument);
}
