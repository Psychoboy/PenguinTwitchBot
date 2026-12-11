using PenguinTwitchBot.Models.Themes;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record AdminThemeDto(
    string Id,
    string Name,
    string Description,
    bool IsDefault,
    bool IsBuiltIn,
    bool IsEnabled,
    bool CanDelete,
    ThemePaletteModel LightPalette,
    ThemePaletteModel DarkPalette);

public sealed record SaveThemeRequest(
    string? Name,
    string? Description,
    bool IsDefault,
    bool IsEnabled,
    ThemePaletteModel? LightPalette,
    ThemePaletteModel? DarkPalette);

public sealed record SetThemeEnabledRequest(bool? Enabled);

public sealed record ThemePreviewDto(ThemeSummaryDto Theme, bool DarkLowContrast, bool LightLowContrast);

public sealed record ParseThemesRequest(string? Json);

public sealed record ImportThemesRequest(IReadOnlyList<SaveThemeRequest>? Themes);

public sealed record ExportThemesRequest(IReadOnlyList<SaveThemeRequest>? Themes);
