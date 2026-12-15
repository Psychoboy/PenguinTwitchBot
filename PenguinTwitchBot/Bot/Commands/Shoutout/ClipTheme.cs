using System.Text.RegularExpressions;

namespace PenguinTwitchBot.Bot.Commands.Shoutout;

public sealed partial record ClipTheme(
    string Id = "classic",
    string Name = "Classic",
    string Style = "classic",
    string AccentColor = "#9146ff",
    string TextColor = "",
    string FrameColor = "",
    int? CornerRadius = null,
    string Font = "",
    int CaptionScale = 100,
    int AvatarSize = 150,
    int GameArtSize = 100,
    string AvatarCorner = "top-left",
    string GameArtCorner = "bottom-right",
    string Animation = "fade",
    bool ShowAvatar = true,
    bool ShowGameArt = true,
    bool ShowCaption = true,
    bool ShowProgressBar = false,
    string CaptionText = "Checkout (name) and follow!",
    string IntroMedia = "",
    int IntroImageSeconds = 3,
    string OutroMedia = "",
    int OutroImageSeconds = 3,
    int MediaVolume = 80,
    bool MediaFullScreen = false)
{
    public const string RandomId = "random";
    public const int MaxNameLength = 50;
    public const int MaxCaptionLength = 120;
    public const int MaxMediaLength = 500;

    public static readonly IReadOnlyList<ClipTheme> BuiltIn =
    [
        new("classic", "Classic", "classic"),
        new("neon", "Neon", "neon"),
        new("glass", "Glass", "glass"),
        new("arcade", "Arcade", "arcade"),
        new("cinema", "Cinema", "cinema"),
        new("polaroid", "Polaroid", "polaroid"),
    ];

    private static readonly string[] Animations = ["fade", "slide", "zoom", "flip"];
    private static readonly string[] Corners = ["top-left", "top-right", "bottom-left", "bottom-right"];
    private static readonly string[] Fonts = ["", "sans", "serif", "mono", "hand", "impact"];

    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > MaxNameLength) return $"Theme names are required and can be at most {MaxNameLength} characters.";
        return FindProblem() is { } problem ? $"Theme '{Name}': {problem}" : null;
    }

    private string? FindProblem()
    {
        if (Id is null || !IdRegex().IsMatch(Id) || Id == RandomId) return "the theme id is not valid.";
        if (!BuiltIn.Any(x => x.Style == Style)) return "unknown base style.";
        if (!IsColor(AccentColor)) return "accent color must be a hex color such as #9146ff.";
        if (TextColor != "" && !IsColor(TextColor)) return "text color must be empty or a hex color.";
        if (FrameColor != "" && !IsColor(FrameColor)) return "frame color must be empty or a hex color.";
        if (CornerRadius is < 0 or > 200) return "corner radius must be between 0 and 200.";
        if (!Fonts.Contains(Font)) return "unknown font.";
        if (CaptionScale is < 50 or > 250) return "caption size must be between 50 and 250 percent.";
        if (AvatarSize is < 40 or > 400) return "avatar size must be between 40 and 400.";
        if (GameArtSize is < 40 or > 400) return "game art size must be between 40 and 400.";
        if (!Corners.Contains(AvatarCorner) || !Corners.Contains(GameArtCorner)) return "unknown corner.";
        if (AvatarCorner == GameArtCorner) return "the avatar and game art need different corners.";
        if (!Animations.Contains(Animation)) return "unknown animation.";
        if (CaptionText is null || CaptionText.Length > MaxCaptionLength) return $"the caption can be at most {MaxCaptionLength} characters.";
        if (!IsMedia(IntroMedia) || !IsMedia(OutroMedia)) return "intro and outro media must come from the media library or be a web address.";
        if (IntroImageSeconds is < 1 or > 30 || OutroImageSeconds is < 1 or > 30) return "images can show for 1 to 30 seconds.";
        if (MediaVolume is < 0 or > 100) return "media volume must be between 0 and 100.";
        return null;
    }

    private static bool IsColor(string? value) => value is not null && HexColorRegex().IsMatch(value);

    private static bool IsMedia(string? value)
    {
        if (value is null || value.Length > MaxMediaLength) return false;
        if (value == "" || (value.StartsWith('/') && !value.StartsWith("//"))) return true;
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"\A[a-z0-9-]{1,64}\z")]
    private static partial Regex IdRegex();
}
