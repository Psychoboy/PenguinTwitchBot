namespace PenguinTwitchBot.Bot.Commands.Shoutout;

public sealed record ShoutoutSettings(
    int CooldownHours = 12,
    bool SendChatMessage = true,
    bool SendTwitchShoutout = true,
    bool CommandUsesAi = true,
    bool CommandPlaysClip = true,
    string DefaultMessage = ShoutoutSettings.StandardMessage,
    string UnknownGameText = "Some boring game",
    string ClipSelection = ShoutoutClipSelections.Featured,
    int PreferredClipAgeDays = 0,
    int MaxClipSeconds = 60,
    string Theme = "classic",
    int Volume = 80,
    IReadOnlyList<ClipTheme>? Themes = null)
{
    public const string StandardMessage = "Go give (name) a follow at https://twitch.tv/(name) - They were last seen playing (game)!";
    public const int MaxMessageLength = 450;
    public const int MaxThemes = 50;
    public const int MaxGameTextLength = 60;

    /// <summary>Built-in themes, replaced by the saved version where one was edited, followed by custom themes.</summary>
    public IReadOnlyList<ClipTheme> GetAllThemes()
    {
        var saved = Themes ?? [];
        return
        [
            .. ClipTheme.BuiltIn.Select(x => saved.FirstOrDefault(s => s.Id == x.Id) ?? x),
            .. saved.Where(s => ClipTheme.BuiltIn.All(x => x.Id != s.Id)),
        ];
    }

    public ClipTheme ResolveTheme()
    {
        var themes = GetAllThemes();
        return Theme == ClipTheme.RandomId
            ? themes[Random.Shared.Next(themes.Count)]
            : themes.FirstOrDefault(x => x.Id == Theme) ?? ClipTheme.BuiltIn[0];
    }

    public string? Validate()
    {
        if (CooldownHours is < 1 or > 720) return "Cooldown must be between 1 and 720 hours.";
        if (string.IsNullOrWhiteSpace(DefaultMessage) || DefaultMessage.Length > MaxMessageLength)
            return $"The default message is required and can be at most {MaxMessageLength} characters.";
        if (string.IsNullOrWhiteSpace(UnknownGameText) || UnknownGameText.Length > MaxGameTextLength)
            return $"The unknown game text is required and can be at most {MaxGameTextLength} characters.";
        if (!ShoutoutClipSelections.All.Contains(ClipSelection)) return "Unknown clip selection.";
        if (PreferredClipAgeDays is < 0 or > 3650) return "Preferred clip age must be between 0 and 3650 days.";
        if (MaxClipSeconds is < 5 or > 60) return "Maximum clip length must be between 5 and 60 seconds.";
        if (Volume is < 0 or > 100) return "Volume must be between 0 and 100.";

        var themes = Themes ?? [];
        if (themes.Count > MaxThemes) return $"At most {MaxThemes} themes can be saved.";
        if (themes.Any(x => x is null)) return "Themes cannot be empty.";
        if (themes.Select(x => x.Validate()).FirstOrDefault(x => x is not null) is { } themeError) return themeError;
        if (themes.DistinctBy(x => x.Id).Count() != themes.Count) return "Each theme needs its own id.";
        if (Theme != ClipTheme.RandomId && GetAllThemes().All(x => x.Id != Theme)) return "Unknown clip theme.";
        return null;
    }
}

public static class ShoutoutClipSelections
{
    public const string Featured = "featured";
    public const string Random = "random";
    public const string MostViewed = "most-viewed";

    public static readonly IReadOnlyList<string> All = [Featured, Random, MostViewed];
}
