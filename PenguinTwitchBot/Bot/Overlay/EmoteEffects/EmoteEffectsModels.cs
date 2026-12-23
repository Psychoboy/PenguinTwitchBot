using PenguinTwitchBot.Database.Bot.Models.Overlay;

namespace PenguinTwitchBot.Bot.Overlay.EmoteEffects;

public static class EmoteSeasons
{
    public const string Off = "off";
    public const string Auto = "auto";
    public const string Christmas = "christmas";
    public const string NewYear = "newyear";
    public const string Valentines = "valentines";
    public const string StPatricks = "stpatricks";
    public const string Halloween = "halloween";
    public const string Birthday = "birthday";
    public const string Custom = "custom";

    public static readonly IReadOnlyList<string> All = [Off, Auto, Christmas, NewYear, Valentines, StPatricks, Halloween, Birthday, Custom];

    public static string ForDate(DateOnly date) => (date.Month, date.Day) switch
    {
        (12, <= 26) => Christmas,
        (12, _) or (1, <= 2) => NewYear,
        (2, >= 7 and <= 14) => Valentines,
        (3, >= 10 and <= 17) => StPatricks,
        (10, >= 15) => Halloween,
        _ => Off,
    };

    public static EmoteSeasonDate? OverrideFor(IEnumerable<EmoteSeasonDate> overrides, DateOnly date) =>
        overrides.FirstOrDefault(range => range.Contains(date));
}

public sealed class EmoteSeasonDate
{
    public int StartMonth { get; set; } = 1;
    public int StartDay { get; set; } = 1;
    public int EndMonth { get; set; } = 1;
    public int EndDay { get; set; } = 1;
    public string Season { get; set; } = EmoteSeasons.Birthday;
    public string CustomImage { get; set; } = "";

    public bool Contains(DateOnly date)
    {
        var day = date.Month * 100 + date.Day;
        var start = StartMonth * 100 + StartDay;
        var end = EndMonth * 100 + EndDay;
        return start <= end ? day >= start && day <= end : day >= start || day <= end;
    }
}

public sealed class EmoteEffectStyle
{
    public int Count { get; set; } = 20;
    public int DurationMs { get; set; } = 4000;
    public int Size { get; set; } = 64;
    public int SizeVariance { get; set; } = 25;
    public double Speed { get; set; } = 1;
    public string Spin { get; set; } = "off";
    public int Tilt { get; set; }
    public int Randomness { get; set; } = 50;
    public bool Seasonal { get; set; } = true;
    public bool Wobble { get; set; }
    public bool Pulse { get; set; }
    public bool Fade { get; set; } = true;
    public bool Glow { get; set; }
    public bool Rainbow { get; set; }

    public static EmoteEffectStyle DefaultFor(string kind) => kind switch
    {
        EmoteEffectKinds.Float => new() { Count = 1, DurationMs = 5000, Size = 56, Wobble = true, Tilt = 15 },
        EmoteEffectKinds.FloatDown => new() { Count = 1, DurationMs = 5000, Size = 56, Wobble = true, Tilt = 15 },
        EmoteEffectKinds.Rain => new() { Count = 40, DurationMs = 5000, Spin = "random", Tilt = 30 },
        EmoteEffectKinds.Fountain => new() { Count = 40, DurationMs = 3500, Spin = "slow" },
        EmoteEffectKinds.Explode => new() { Count = 40, DurationMs = 2500, Size = 72, Spin = "fast" },
        EmoteEffectKinds.Firework => new() { Count = 30, DurationMs = 3500, Glow = true },
        EmoteEffectKinds.Bounce => new() { Count = 8, DurationMs = 10000, Size = 80, SizeVariance = 0 },
        EmoteEffectKinds.Balls => new() { Count = 15, DurationMs = 9000, Size = 72 },
        EmoteEffectKinds.Pile => new() { Count = 30, DurationMs = 8000, Tilt = 45 },
        EmoteEffectKinds.Vortex => new() { Count = 30, DurationMs = 3000, Spin = "fast" },
        EmoteEffectKinds.Orbit => new() { Count = 12, DurationMs = 6000, SizeVariance = 0 },
        EmoteEffectKinds.Wave => new() { Count = 20, DurationMs = 6000, SizeVariance = 0 },
        EmoteEffectKinds.Spell => new() { Count = 120, DurationMs = 5000, Size = 32, SizeVariance = 0, Pulse = true, Randomness = 20, Seasonal = false },
        EmoteEffectKinds.Stamp => new() { Count = 1, DurationMs = 2500, Size = 420, SizeVariance = 0 },
        EmoteEffectKinds.Stampede => new() { Count = 30, DurationMs = 4000, Size = 72, Wobble = true },
        EmoteEffectKinds.Cube => new() { Count = 96, DurationMs = 5000, Size = 48, SizeVariance = 0 },
        EmoteEffectKinds.Splosion => new() { Count = 150 },
        _ => new(),
    };
}

public sealed class EmoteComboLevel
{
    public int Count { get; set; }
    public string Effect { get; set; } = EmoteEffectKinds.Explode;
}

public sealed class EmoteComboSettings
{
    public bool Enabled { get; set; } = true;
    public int Threshold { get; set; } = 5;
    public int WindowSeconds { get; set; } = 10;
    public bool ShowCounter { get; set; } = true;
    public string CounterPosition { get; set; } = "top-right";
    public bool LevelEffects { get; set; } = true;
    public bool FireTrigger { get; set; } = true;
    public List<EmoteComboLevel> Levels { get; set; } =
    [
        new() { Count = 10, Effect = EmoteEffectKinds.Explode },
        new() { Count = 25, Effect = EmoteEffectKinds.Firework },
        new() { Count = 50, Effect = EmoteEffectKinds.Stamp },
    ];
}

public sealed class EmoteSeasonalSettings
{
    public string Mode { get; set; } = EmoteSeasons.Auto;
    public string CustomImage { get; set; } = "";
    public int Chance { get; set; } = 100;
    public int Scale { get; set; } = 100;
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public bool Ambient { get; set; }
    public List<EmoteSeasonDate> DateOverrides { get; set; } = [];
}

public sealed class EmoteEffectsSettings
{
    public int Version { get; set; } = 1;
    public bool PassiveEnabled { get; set; } = true;
    public string PassiveEffect { get; set; } = EmoteEffectKinds.Float;
    public List<string> Providers { get; set; } = ["twitch", "bttv", "ffz", "7tv"];
    public List<string> BlockedEmotes { get; set; } = [];
    public bool IgnoreKnownBots { get; set; } = true;
    public string PassiveMinimumRank { get; set; } = "viewer";
    public int MaxEmotesPerMessage { get; set; } = 5;
    public bool CountDuplicates { get; set; } = true;
    public int PassiveUserCooldownSeconds { get; set; }
    public int SpawnBudgetPerSecond { get; set; } = 60;
    public int MaxCountPerEffect { get; set; } = 100;
    public int MaxSpellLength { get; set; } = 12;
    public List<string> FallbackEmotes { get; set; } = [];
    public bool FallbackRandomChannelEmotes { get; set; } = true;
    public bool CommandsRequireEmotes { get; set; }
    public bool ReplyWithUsage { get; set; } = true;
    public List<string> SplosionStyles { get; set; } = [EmoteEffectKinds.Explode, EmoteEffectKinds.Firework, EmoteEffectKinds.Fountain, EmoteEffectKinds.Cube];
    public Dictionary<string, EmoteEffectStyle> Effects { get; set; } = EmoteEffectKinds.All.ToDictionary(kind => kind, EmoteEffectStyle.DefaultFor);
    public EmoteComboSettings Combo { get; set; } = new();
    public EmoteSeasonalSettings Seasonal { get; set; } = new();

    public EmoteEffectStyle StyleFor(string kind) =>
        Effects.TryGetValue(kind, out var style) ? style : EmoteEffectStyle.DefaultFor(kind);
}

public sealed record EmoteSpawnRequest(
    string Effect,
    IReadOnlyList<EmoteImage> Emotes,
    string Source,
    int? Count = null,
    int? DurationMs = null,
    int? Size = null,
    string? Spin = null,
    string? Text = null,
    bool IgnoreLimits = false);

public sealed record EmoteImage(string Name, string Url);

public static class EmoteEffectSources
{
    public const string Passive = "passive";
    public const string Command = "command";
    public const string SubAction = "subaction";
    public const string Combo = "combo";
    public const string Test = "test";
}
