using System.Globalization;
using System.Text.Json.Serialization;

namespace PenguinTwitchBot.Models.Themes;

public class CustomThemeModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public bool IsBuiltIn { get; set; }
    public bool IsEnabled { get; set; } = true;

    public ThemePaletteModel LightPalette { get; set; } = new();
    public ThemePaletteModel DarkPalette { get; set; } = new();

    public CustomThemeModel Clone(string newName)
    {
        return new CustomThemeModel
        {
            Id = Guid.NewGuid().ToString(),
            Name = newName,
            Description = Description,
            IsDefault = false,
            IsBuiltIn = false,
            IsEnabled = true,
            LightPalette = LightPalette.Clone(),
            DarkPalette = DarkPalette.Clone()
        };
    }
}

public class ThemePaletteModel
{
    public string? Primary { get; set; }
    public string? Secondary { get; set; }
    public string? Tertiary { get; set; }
    public string? Info { get; set; }
    public string? Success { get; set; }
    public string? Warning { get; set; }
    public string? Error { get; set; }
    public string? Dark { get; set; }
    public string? PrimaryContrastText { get; set; }
    public string? SecondaryContrastText { get; set; }
    public string? TertiaryContrastText { get; set; }
    public string? InfoContrastText { get; set; }
    public string? SuccessContrastText { get; set; }
    public string? WarningContrastText { get; set; }
    public string? ErrorContrastText { get; set; }
    public string? DarkContrastText { get; set; }

    public string? Background { get; set; }
    public string? BackgroundGray { get; set; }
    public string? Surface { get; set; }

    public string? AppbarBackground { get; set; }
    public string? AppbarText { get; set; }

    public string? DrawerBackground { get; set; }
    public string? DrawerText { get; set; }
    public string? DrawerIcon { get; set; }

    public string? TextPrimary { get; set; }
    public string? TextSecondary { get; set; }
    public string? TextDisabled { get; set; }

    public string? ActionDefault { get; set; }
    public string? ActionDisabled { get; set; }
    public string? ActionDisabledBackground { get; set; }

    public string? LinesDefault { get; set; }
    public string? LinesInputs { get; set; }
    public string? TableLines { get; set; }
    public string? TableStriped { get; set; }
    public string? TableHover { get; set; }
    public string? Divider { get; set; }
    public string? DividerLight { get; set; }

    public static string GetContrastTextColor(string? colorString, string? overrideColor = null)
    {
        try
        {
            var background = ThemeColor.Parse(string.IsNullOrWhiteSpace(colorString) ? "#000000" : colorString);
            return ColorToString(GetContrastText(background, overrideColor));
        }
        catch
        {
            return "#FFFFFF";
        }
    }

    public static double GetContrastRatio(string? foregroundColor, string? backgroundColor)
    {
        try
        {
            var foregroundLuminance = GetRelativeLuminance(ThemeColor.Parse(foregroundColor));
            var backgroundLuminance = GetRelativeLuminance(ThemeColor.Parse(backgroundColor));
            var lighter = Math.Max(foregroundLuminance, backgroundLuminance);
            var darker = Math.Min(foregroundLuminance, backgroundLuminance);
            return (lighter + 0.05) / (darker + 0.05);
        }
        catch
        {
            return 0;
        }
    }

    private static ThemeColor GetContrastText(ThemeColor background, string? overrideColor)
    {
        if (!string.IsNullOrWhiteSpace(overrideColor))
        {
            if (ThemeColor.TryParse(overrideColor, out var parsedOverride))
            {
                return parsedOverride;
            }
        }

        var luminance = GetRelativeLuminance(background);
        return luminance > 0.179 ? new ThemeColor(0, 0, 0) : new ThemeColor(255, 255, 255);
    }

    private static double GetRelativeLuminance(ThemeColor color)
    {
        static double Linearize(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linearize(color.R)
            + 0.7152 * Linearize(color.G)
            + 0.0722 * Linearize(color.B);
    }

    public static string ColorToString(ThemeColor color) => color.A < 255 ? color.ToHexA() : color.ToHex();

    public static string ToRoundedRgbaString(ThemeColor color, int decimals = 2)
    {
        if (color.A == 255)
        {
            return color.ToHex();
        }
        var alpha = Math.Round(color.A / 255.0, decimals);
        return $"rgba({color.R},{color.G},{color.B},{alpha.ToString("0.##", CultureInfo.InvariantCulture)})";
    }

    public static string NormalizeColor(string? colorStr)
    {
        if (string.IsNullOrWhiteSpace(colorStr)) return string.Empty;
        var trimmed = colorStr.Trim();

        return ThemeColor.TryParse(trimmed, out var color) ? ColorToString(color) : string.Empty;
    }

    public static ThemePaletteModel DefaultLight() => new()
    {
        Primary = "#594ae2",
        Secondary = "#ff4081",
        Tertiary = "#1ec8a5",
        Info = "#2196f3",
        Success = "#00c853",
        Warning = "#ff9800",
        Error = "#f44336",
        Dark = "#424242",
        Background = "#ffffff",
        BackgroundGray = "#f5f5f5",
        Surface = "#ffffff",
        AppbarBackground = "#594ae2",
        AppbarText = "#ffffff",
        DrawerBackground = "#ffffff",
        DrawerText = "#424242",
        DrawerIcon = "#616161",
        TextPrimary = "#424242",
        TextSecondary = "#00000089",
        TextDisabled = "#00000060",
        ActionDefault = "#00000089",
        ActionDisabled = "#00000042",
        ActionDisabledBackground = "#0000001e",
        LinesDefault = "#0000001e",
        LinesInputs = "#bdbdbd",
        TableLines = "#e0e0e0",
        TableStriped = "#00000005",
        TableHover = "#0000000a",
        Divider = "#e0e0e0",
        DividerLight = "#0000000f"
    };

    public static ThemePaletteModel DefaultDark() => new()
    {
        Primary = "#776be7",
        Secondary = "#ff4081",
        Tertiary = "#1ec8a5",
        Info = "#3299ff",
        Success = "#0bba83",
        Warning = "#ffa800",
        Error = "#f64e62",
        Dark = "#27272f",
        Background = "#32333d",
        BackgroundGray = "#27272f",
        Surface = "#373740",
        AppbarBackground = "#27272f",
        AppbarText = "#ffffffb2",
        DrawerBackground = "#27272f",
        DrawerText = "#ffffff7f",
        DrawerIcon = "#ffffff7f",
        TextPrimary = "#ffffffb2",
        TextSecondary = "#ffffff7f",
        TextDisabled = "#ffffff33",
        ActionDefault = "#adadb1",
        ActionDisabled = "#ffffff42",
        ActionDisabledBackground = "#ffffff1e",
        LinesDefault = "#ffffff1e",
        LinesInputs = "#ffffff4c",
        TableLines = "#ffffff1e",
        TableStriped = "#ffffff33",
        TableHover = "#0000000a",
        Divider = "#ffffff1e",
        DividerLight = "#ffffff0f"
    };

    public ThemePaletteModel Clone()
    {
        return new ThemePaletteModel
        {
            Primary = Primary,
            Secondary = Secondary,
            Tertiary = Tertiary,
            Info = Info,
            Success = Success,
            Warning = Warning,
            Error = Error,
            Dark = Dark,
            PrimaryContrastText = PrimaryContrastText,
            SecondaryContrastText = SecondaryContrastText,
            TertiaryContrastText = TertiaryContrastText,
            InfoContrastText = InfoContrastText,
            SuccessContrastText = SuccessContrastText,
            WarningContrastText = WarningContrastText,
            ErrorContrastText = ErrorContrastText,
            DarkContrastText = DarkContrastText,
            Background = Background,
            BackgroundGray = BackgroundGray,
            Surface = Surface,
            AppbarBackground = AppbarBackground,
            AppbarText = AppbarText,
            DrawerBackground = DrawerBackground,
            DrawerText = DrawerText,
            DrawerIcon = DrawerIcon,
            TextPrimary = TextPrimary,
            TextSecondary = TextSecondary,
            TextDisabled = TextDisabled,
            ActionDefault = ActionDefault,
            ActionDisabled = ActionDisabled,
            ActionDisabledBackground = ActionDisabledBackground,
            LinesDefault = LinesDefault,
            LinesInputs = LinesInputs,
            TableLines = TableLines,
            TableStriped = TableStriped,
            TableHover = TableHover,
            Divider = Divider,
            DividerLight = DividerLight
        };
    }

    public void NormalizeColors()
    {
        Primary = NormalizeColor(Primary);
        Secondary = NormalizeColor(Secondary);
        Tertiary = NormalizeColor(Tertiary);
        Info = NormalizeColor(Info);
        Success = NormalizeColor(Success);
        Warning = NormalizeColor(Warning);
        Error = NormalizeColor(Error);
        Dark = NormalizeColor(Dark);
        PrimaryContrastText = NormalizeColor(PrimaryContrastText);
        SecondaryContrastText = NormalizeColor(SecondaryContrastText);
        TertiaryContrastText = NormalizeColor(TertiaryContrastText);
        InfoContrastText = NormalizeColor(InfoContrastText);
        SuccessContrastText = NormalizeColor(SuccessContrastText);
        WarningContrastText = NormalizeColor(WarningContrastText);
        ErrorContrastText = NormalizeColor(ErrorContrastText);
        DarkContrastText = NormalizeColor(DarkContrastText);
        Background = NormalizeColor(Background);
        BackgroundGray = NormalizeColor(BackgroundGray);
        Surface = NormalizeColor(Surface);
        AppbarBackground = NormalizeColor(AppbarBackground);
        AppbarText = NormalizeColor(AppbarText);
        DrawerBackground = NormalizeColor(DrawerBackground);
        DrawerText = NormalizeColor(DrawerText);
        DrawerIcon = NormalizeColor(DrawerIcon);
        TextPrimary = NormalizeColor(TextPrimary);
        TextSecondary = NormalizeColor(TextSecondary);
        TextDisabled = NormalizeColor(TextDisabled);
        ActionDefault = NormalizeColor(ActionDefault);
        ActionDisabled = NormalizeColor(ActionDisabled);
        ActionDisabledBackground = NormalizeColor(ActionDisabledBackground);
        LinesDefault = NormalizeColor(LinesDefault);
        LinesInputs = NormalizeColor(LinesInputs);
        TableLines = NormalizeColor(TableLines);
        TableStriped = NormalizeColor(TableStriped);
        TableHover = NormalizeColor(TableHover);
        Divider = NormalizeColor(Divider);
        DividerLight = NormalizeColor(DividerLight);
    }
}

