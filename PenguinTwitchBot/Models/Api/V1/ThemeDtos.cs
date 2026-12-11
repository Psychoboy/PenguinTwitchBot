using PenguinTwitchBot.Models.Themes;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ThemePaletteDto(
    string? Primary,
    string? Secondary,
    string? Tertiary,
    string? Info,
    string? Success,
    string? Warning,
    string? Error,
    string? Dark,
    string PrimaryContrastText,
    string SecondaryContrastText,
    string TertiaryContrastText,
    string InfoContrastText,
    string SuccessContrastText,
    string WarningContrastText,
    string ErrorContrastText,
    string DarkContrastText,
    string? Background,
    string? BackgroundGray,
    string? Surface,
    string? AppbarBackground,
    string? AppbarText,
    string? DrawerBackground,
    string? DrawerText,
    string? DrawerIcon,
    string? TextPrimary,
    string? TextSecondary,
    string? TextDisabled,
    string? ActionDefault,
    string? ActionDisabled,
    string? ActionDisabledBackground,
    string? LinesDefault,
    string? LinesInputs,
    string? TableLines,
    string? TableStriped,
    string? TableHover,
    string? Divider,
    string? DividerLight)
{
    public static ThemePaletteDto FromModel(ThemePaletteModel model, bool isDark)
    {
        var defaults = isDark ? DarkDefaults : LightDefaults;
        var primary = Pick(model.Primary, defaults.Primary);
        var secondary = Pick(model.Secondary, defaults.Secondary);
        var tertiary = Pick(model.Tertiary, defaults.Tertiary);
        var info = Pick(model.Info, defaults.Info);
        var success = Pick(model.Success, defaults.Success);
        var warning = Pick(model.Warning, defaults.Warning);
        var error = Pick(model.Error, defaults.Error);
        var dark = Pick(model.Dark, defaults.Dark);

        return new ThemePaletteDto(
            Primary: primary,
            Secondary: secondary,
            Tertiary: tertiary,
            Info: info,
            Success: success,
            Warning: warning,
            Error: error,
            Dark: dark,
            PrimaryContrastText: ThemePaletteModel.GetContrastTextColor(primary, model.PrimaryContrastText),
            SecondaryContrastText: ThemePaletteModel.GetContrastTextColor(secondary, model.SecondaryContrastText),
            TertiaryContrastText: ThemePaletteModel.GetContrastTextColor(tertiary, model.TertiaryContrastText),
            InfoContrastText: ThemePaletteModel.GetContrastTextColor(info, model.InfoContrastText),
            SuccessContrastText: ThemePaletteModel.GetContrastTextColor(success, model.SuccessContrastText),
            WarningContrastText: ThemePaletteModel.GetContrastTextColor(warning, model.WarningContrastText),
            ErrorContrastText: ThemePaletteModel.GetContrastTextColor(error, model.ErrorContrastText),
            DarkContrastText: ThemePaletteModel.GetContrastTextColor(dark, model.DarkContrastText),
            Background: Pick(model.Background, defaults.Background),
            BackgroundGray: Pick(model.BackgroundGray, defaults.BackgroundGray),
            Surface: Pick(model.Surface, defaults.Surface),
            AppbarBackground: Pick(model.AppbarBackground, defaults.AppbarBackground),
            AppbarText: Pick(model.AppbarText, defaults.AppbarText),
            DrawerBackground: Pick(model.DrawerBackground, defaults.DrawerBackground),
            DrawerText: Pick(model.DrawerText, defaults.DrawerText),
            DrawerIcon: Pick(model.DrawerIcon, defaults.DrawerIcon),
            TextPrimary: Pick(model.TextPrimary, defaults.TextPrimary),
            TextSecondary: Pick(model.TextSecondary, defaults.TextSecondary),
            TextDisabled: Pick(model.TextDisabled, defaults.TextDisabled),
            ActionDefault: Pick(model.ActionDefault, defaults.ActionDefault),
            ActionDisabled: Pick(model.ActionDisabled, defaults.ActionDisabled),
            ActionDisabledBackground: Pick(model.ActionDisabledBackground, defaults.ActionDisabledBackground),
            LinesDefault: Pick(model.LinesDefault, defaults.LinesDefault),
            LinesInputs: Pick(model.LinesInputs, defaults.LinesInputs),
            TableLines: Pick(model.TableLines, defaults.TableLines),
            TableStriped: Pick(model.TableStriped, defaults.TableStriped),
            TableHover: Pick(model.TableHover, defaults.TableHover),
            Divider: Pick(model.Divider, defaults.Divider),
            DividerLight: Pick(model.DividerLight, defaults.DividerLight));
    }

    private static string Pick(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private sealed record PaletteDefaults(
        string Primary,
        string Secondary,
        string Tertiary,
        string Info,
        string Success,
        string Warning,
        string Error,
        string Dark,
        string Background,
        string BackgroundGray,
        string Surface,
        string AppbarBackground,
        string AppbarText,
        string DrawerBackground,
        string DrawerText,
        string DrawerIcon,
        string TextPrimary,
        string TextSecondary,
        string TextDisabled,
        string ActionDefault,
        string ActionDisabled,
        string ActionDisabledBackground,
        string LinesDefault,
        string LinesInputs,
        string TableLines,
        string TableStriped,
        string TableHover,
        string Divider,
        string DividerLight);

    private static readonly PaletteDefaults LightDefaults = new(
        Primary: "#594AE2",
        Secondary: "#FF4081",
        Tertiary: "#1EC8A5",
        Info: "#2196F3",
        Success: "#00C853",
        Warning: "#FF9800",
        Error: "#F44336",
        Dark: "#424242",
        Background: "#FFFFFF",
        BackgroundGray: "#F5F5F5",
        Surface: "#FFFFFF",
        AppbarBackground: "#594AE2",
        AppbarText: "#FFFFFF",
        DrawerBackground: "#FFFFFF",
        DrawerText: "#424242",
        DrawerIcon: "#616161",
        TextPrimary: "#424242",
        TextSecondary: "rgba(0,0,0,0.54)",
        TextDisabled: "rgba(0,0,0,0.38)",
        ActionDefault: "rgba(0,0,0,0.54)",
        ActionDisabled: "rgba(0,0,0,0.26)",
        ActionDisabledBackground: "rgba(0,0,0,0.12)",
        LinesDefault: "rgba(0,0,0,0.12)",
        LinesInputs: "#BDBDBD",
        TableLines: "rgba(224,224,224,1)",
        TableStriped: "rgba(0,0,0,0.02)",
        TableHover: "rgba(0,0,0,0.04)",
        Divider: "#E0E0E0",
        DividerLight: "rgba(0,0,0,0.08)");

    private static readonly PaletteDefaults DarkDefaults = new(
        Primary: "#776BE7",
        Secondary: "#FF4081",
        Tertiary: "#1EC8A5",
        Info: "#3299FF",
        Success: "#0BBA83",
        Warning: "#FFA800",
        Error: "#F64E62",
        Dark: "#27272F",
        Background: "#1A1A27",
        BackgroundGray: "#151521",
        Surface: "#1E1E2D",
        AppbarBackground: "#1A1A27",
        AppbarText: "rgba(255,255,255,0.70)",
        DrawerBackground: "#1A1A27",
        DrawerText: "rgba(255,255,255,0.70)",
        DrawerIcon: "rgba(255,255,255,0.50)",
        TextPrimary: "rgba(255,255,255,0.87)",
        TextSecondary: "rgba(255,255,255,0.60)",
        TextDisabled: "rgba(255,255,255,0.38)",
        ActionDefault: "#ADADB1",
        ActionDisabled: "rgba(255,255,255,0.26)",
        ActionDisabledBackground: "rgba(255,255,255,0.12)",
        LinesDefault: "rgba(255,255,255,0.12)",
        LinesInputs: "rgba(255,255,255,0.30)",
        TableLines: "rgba(255,255,255,0.12)",
        TableStriped: "rgba(255,255,255,0.02)",
        TableHover: "rgba(255,255,255,0.04)",
        Divider: "rgba(255,255,255,0.12)",
        DividerLight: "rgba(255,255,255,0.06)");
}

public sealed record ThemeSummaryDto(
    string Id,
    string Name,
    string Description,
    bool IsDefault,
    bool IsBuiltIn,
    bool IsEnabled,
    ThemePaletteDto LightPalette,
    ThemePaletteDto DarkPalette)
{
    public static ThemeSummaryDto FromModel(CustomThemeModel model) => new(
        Id: model.Id,
        Name: model.Name,
        Description: model.Description,
        IsDefault: model.IsDefault,
        IsBuiltIn: model.IsBuiltIn,
        IsEnabled: model.IsEnabled,
        LightPalette: ThemePaletteDto.FromModel(model.LightPalette, isDark: false),
        DarkPalette: ThemePaletteDto.FromModel(model.DarkPalette, isDark: true));
}

public sealed record ThemesResponseDto(
    IReadOnlyList<ThemeSummaryDto> Items,
    int TotalCount,
    string DefaultThemeId);

public sealed record ThemePreferenceDto(
    string ThemeId,
    bool IsDarkMode);

public sealed record UpdateThemePreferenceRequest(
    string ThemeId,
    bool IsDarkMode);
