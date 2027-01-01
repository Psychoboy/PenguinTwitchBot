namespace PenguinTwitchBot.Bot.Commands.Games.Records;

public enum ScoreRecordKind
{
    // Every winner gets the same score, so only wins are worth ranking.
    None,
    Score,
    Time
}

public sealed record ScoredGame(string Key, string Name, ScoreRecordKind Record, params string[] Aliases);

public static class ScoredGames
{
    public const string Parachute = "parachute";
    public const string Plinko = "plinko";
    public const string Balloon = "balloon";
    public const string Golf = "golf";
    public const string Platforms = "platforms";
    public const string Racing = "racing";
    public const string Elimination = "elimination";
    public const string Derby = "derby";
    public const string TimeTrial = "timetrial";

    public static readonly IReadOnlyList<ScoredGame> All =
    [
        new(Parachute, "Parachute Drop", ScoreRecordKind.Score, "drop"),
        new(Plinko, "Plinko Bounce", ScoreRecordKind.Score),
        new(Balloon, "Balloon Ascent", ScoreRecordKind.Score, "float"),
        new(Golf, "Golf", ScoreRecordKind.Score, "putt", "chip"),
        new(Platforms, "Platforms Roulette", ScoreRecordKind.Score, "platform"),
        new(Racing, "Racing", ScoreRecordKind.None, "race", "grandprix", "kart"),
        new(Elimination, "Racing Elimination", ScoreRecordKind.None),
        new(Derby, "Destruction Derby", ScoreRecordKind.Score, "destructionderby"),
        new(TimeTrial, "Time Trial", ScoreRecordKind.Time, "tt", "time")
    ];

    // Time trials are always run alone.
    public static readonly IReadOnlyList<ScoredGame> RoundGames = [.. All.Where(game => game.Key != TimeTrial)];

    public static ScoredGame? Find(string? name)
    {
        var key = (name ?? string.Empty).Replace(" ", string.Empty).Trim().TrimStart('!');
        return All.FirstOrDefault(game =>
            game.Key.Equals(key, StringComparison.OrdinalIgnoreCase) ||
            game.Name.Replace(" ", string.Empty).Equals(key, StringComparison.OrdinalIgnoreCase) ||
            game.Aliases.Contains(key, StringComparer.OrdinalIgnoreCase));
    }

    public static string NameOf(string key) => Find(key)?.Name ?? key;

    public static string ForRacingMode(RacingGameMode mode) => mode switch
    {
        RacingGameMode.Elimination => Elimination,
        RacingGameMode.DestructionDerby => Derby,
        _ => Racing
    };

    public static string FormatValue(ScoredGame game, int score, double? timeSeconds) =>
        game.Record != ScoreRecordKind.Time ? score.ToString("N0") : timeSeconds is { } time ? $"{time:0.00}s" : "no time";

    public static DateTime? PeriodStart(string? period, DateTime nowUtc) => period?.ToLowerInvariant() switch
    {
        "week" => StartOfWeek(nowUtc),
        "month" => new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc),
        _ => null
    };

    public static DateTime StartOfWeek(DateTime nowUtc) => nowUtc.Date.AddDays(-(((int)nowUtc.DayOfWeek + 6) % 7));
}
