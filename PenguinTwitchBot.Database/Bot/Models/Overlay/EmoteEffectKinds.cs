namespace PenguinTwitchBot.Database.Bot.Models.Overlay;

public static class EmoteEffectsWidget
{
    public const string Type = "emotes";
}

public static class EmoteEffectKinds
{
    public const string Float = "float";
    public const string FloatDown = "floatdown";
    public const string Rain = "rain";
    public const string Fountain = "fountain";
    public const string Explode = "explode";
    public const string Firework = "firework";
    public const string Bounce = "bounce";
    public const string Balls = "balls";
    public const string Pile = "pile";
    public const string Vortex = "vortex";
    public const string Orbit = "orbit";
    public const string Wave = "wave";
    public const string Spell = "spell";
    public const string Stamp = "stamp";
    public const string Stampede = "stampede";
    public const string Cube = "cube";
    public const string Splosion = "splosion";

    public static readonly IReadOnlyList<string> All =
        [Float, FloatDown, Rain, Fountain, Explode, Firework, Bounce, Balls, Pile, Vortex, Orbit, Wave, Spell, Stamp, Stampede, Cube, Splosion];

    /// <summary>Effects an Emote Splosion can pick from.</summary>
    public static readonly IReadOnlyList<string> SplosionChoices = [.. All.Where(kind => kind is not (Spell or Stamp or Splosion))];

    public static readonly IReadOnlyDictionary<string, string> DisplayNames = new Dictionary<string, string>
    {
        [Float] = "Float Up",
        [FloatDown] = "Float Down",
        [Rain] = "Rain",
        [Fountain] = "Fountain",
        [Explode] = "Explode",
        [Firework] = "Firework",
        [Bounce] = "Bounce",
        [Balls] = "Bouncy Balls",
        [Pile] = "Pile Up",
        [Vortex] = "Vortex",
        [Orbit] = "Orbit",
        [Wave] = "Wave",
        [Spell] = "Spell Text",
        [Stamp] = "Giant Stamp",
        [Stampede] = "Stampede",
        [Cube] = "Emote Cube",
        [Splosion] = "Emote Splosion",
    };

    public static bool IsKnown(string? kind) => kind != null && All.Contains(kind);

    public static string CommandFor(string kind) => kind switch
    {
        Spell => "emotetext",
        Float => "emotefloatup",
        _ => $"emote{kind}",
    };
}

public static class EmoteSpinModes
{
    public static readonly IReadOnlyList<string> All = ["off", "slow", "fast", "random"];
}
