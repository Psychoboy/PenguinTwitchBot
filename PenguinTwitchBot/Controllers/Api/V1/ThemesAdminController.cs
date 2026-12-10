using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MudBlazor;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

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

[ApiController]
[Route("api/v1/admin/themes")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class ThemesAdminController(ICustomThemeService themeService, ILogger<ThemesAdminController> logger) : ControllerBase
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 500;
    public const int MaxColorLength = 64;
    public const int MaxImportJsonLength = 5 * 1024 * 1024;
    public const int MaxImportCount = 100;
    private const double MinimumContrastRatio = 4.5;

    private static readonly PropertyInfo[] ColorProperties = typeof(ThemePaletteModel)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.PropertyType == typeof(string) && p.CanRead && p.CanWrite)
        .ToArray();

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AdminThemeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminThemeDto>>> GetThemes() =>
        Ok((await themeService.GetThemesAsync()).Select(Map).ToList());

    [HttpGet("template")]
    [ProducesResponseType(typeof(AdminThemeDto), StatusCodes.Status200OK)]
    public ActionResult<AdminThemeDto> GetTemplate()
    {
        var defaults = new MudTheme();
        return Ok(new AdminThemeDto(
            string.Empty,
            "New Custom Theme",
            "Custom theme created by streamer",
            false,
            false,
            true,
            true,
            ThemePaletteModel.FromPalette(defaults.PaletteLight),
            ThemePaletteModel.FromPalette(defaults.PaletteDark)));
    }

    [HttpPost]
    [ProducesResponseType(typeof(AdminThemeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminThemeDto>> Create([FromBody] SaveThemeRequest? request)
    {
        if (Validate(request) is { } error) return BadRequestProblem(error);

        var theme = ToModel(request!, Guid.CreateVersion7().ToString());
        await WriteLock.WaitAsync();
        try
        {
            await themeService.SaveThemeAsync(theme);
        }
        finally
        {
            WriteLock.Release();
        }
        var saved = await themeService.GetThemeByIdAsync(theme.Id) ?? theme;
        return StatusCode(StatusCodes.Status201Created, Map(saved));
    }

    [HttpPut("{id}")]
    [ProducesResponseType(typeof(AdminThemeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminThemeDto>> Update(string id, [FromBody] SaveThemeRequest? request)
    {
        if (Validate(request) is { } error) return BadRequestProblem(error);

        await WriteLock.WaitAsync();
        try
        {
            var existing = await themeService.GetThemeByIdAsync(id);
            if (existing is null) return NotFoundProblem();
            if (existing.IsDefault && !request!.IsDefault)
            {
                return ConflictProblem("This is the default theme. Set another theme as the default first.");
            }

            var theme = ToModel(request!, existing.Id);
            theme.IsBuiltIn = existing.IsBuiltIn;
            await themeService.SaveThemeAsync(theme);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(Map(await themeService.GetThemeByIdAsync(id) ?? throw new InvalidOperationException("Saved theme was not found.")));
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(string id)
    {
        await WriteLock.WaitAsync();
        try
        {
            var existing = await themeService.GetThemeByIdAsync(id);
            if (existing is null) return NotFoundProblem();
            if (!CanDelete(existing))
            {
                return ConflictProblem(existing.IsDefault
                    ? "The default theme cannot be deleted. Set another theme as the default first."
                    : "The built-in default theme cannot be deleted.");
            }
            await themeService.DeleteThemeAsync(existing.Id);
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    [HttpPut("{id}/enabled")]
    [ProducesResponseType(typeof(AdminThemeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminThemeDto>> SetEnabled(string id, [FromBody] SetThemeEnabledRequest? request)
    {
        if (request?.Enabled is not { } enabled) return BadRequestProblem("enabled is required.");

        await WriteLock.WaitAsync();
        try
        {
            var existing = await themeService.GetThemeByIdAsync(id);
            if (existing is null) return NotFoundProblem();
            if (existing.IsDefault && !enabled) return ConflictProblem("The default theme cannot be disabled.");
            await themeService.SetThemeEnabledAsync(existing.Id, enabled);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(Map((await themeService.GetThemeByIdAsync(id))!));
    }

    [HttpPut("{id}/default")]
    [ProducesResponseType(typeof(AdminThemeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminThemeDto>> SetDefault(string id)
    {
        await WriteLock.WaitAsync();
        try
        {
            var existing = await themeService.GetThemeByIdAsync(id);
            if (existing is null) return NotFoundProblem();
            await themeService.SetDefaultThemeAsync(existing.Id);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(Map((await themeService.GetThemeByIdAsync(id))!));
    }

    [HttpPost("{id}/duplicate")]
    [ProducesResponseType(typeof(AdminThemeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminThemeDto>> Duplicate(string id)
    {
        CustomThemeModel copy;
        await WriteLock.WaitAsync();
        try
        {
            var existing = await themeService.GetThemeByIdAsync(id);
            if (existing is null) return NotFoundProblem();
            copy = existing.Clone(Truncate($"{existing.Name} (Copy)", MaxNameLength));
            await themeService.SaveThemeAsync(copy);
        }
        finally
        {
            WriteLock.Release();
        }
        return StatusCode(StatusCodes.Status201Created, Map(await themeService.GetThemeByIdAsync(copy.Id) ?? copy));
    }

    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPresets()
    {
        await WriteLock.WaitAsync();
        try
        {
            await themeService.ResetToDefaultsAsync();
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    [HttpPost("preview")]
    [ProducesResponseType(typeof(ThemePreviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<ThemePreviewDto> Preview([FromBody] SaveThemeRequest? request)
    {
        if (request?.LightPalette is null || request.DarkPalette is null) return BadRequestProblem("Both palettes are required.");
        if ((PaletteError(request.LightPalette, "Light") ?? PaletteError(request.DarkPalette, "Dark")) is { } error) return BadRequestProblem(error);

        var model = ToModel(request, "preview");
        var summary = ThemeSummaryDto.FromModel(model);
        return Ok(new ThemePreviewDto(
            summary,
            HasLowContrastOverrides(model.DarkPalette, summary.DarkPalette),
            HasLowContrastOverrides(model.LightPalette, summary.LightPalette)));
    }

    [HttpGet("{id}/export")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportTheme(string id)
    {
        var theme = await themeService.GetThemeByIdAsync(id);
        if (theme is null) return NotFoundProblem();
        return JsonFile(themeService.ExportThemeToJson(theme), $"Theme_{SafeFileName(theme.Name)}_{DateTime.Now:yyyyMMdd_HHmmss}.json");
    }

    [HttpGet("export")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportAll()
    {
        var themes = await themeService.GetThemesAsync();
        return JsonFile(themeService.ExportThemesToJson(themes), $"Themes_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.json");
    }

    [HttpPost("export")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public IActionResult ExportDraft([FromBody] SaveThemeRequest? request)
    {
        if (Validate(request) is { } error) return BadRequestProblem(error);
        var theme = ToModel(request!, string.Empty);
        return JsonFile(themeService.ExportThemeToJson(theme), $"Theme_{SafeFileName(theme.Name)}_{DateTime.Now:yyyyMMdd_HHmmss}.json");
    }

    [HttpPost("import/parse")]
    [RequestSizeLimit(MaxImportJsonLength + 64 * 1024)]
    [ProducesResponseType(typeof(IReadOnlyList<AdminThemeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<AdminThemeDto>> ParseImport([FromBody] ParseThemesRequest? request)
    {
        var json = request?.Json;
        if (string.IsNullOrWhiteSpace(json)) return BadRequestProblem("No JSON content provided.");
        if (json.Length > MaxImportJsonLength) return BadRequestProblem("Theme JSON is too large.");

        List<CustomThemeModel> parsed;
        try
        {
            parsed = themeService.ParseThemesFromJson(json);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return BadRequestProblem($"Failed to parse theme JSON: {ex.Message}");
        }

        if (parsed.Count == 0) return BadRequestProblem("No valid themes found in the JSON.");
        if (parsed.Count > MaxImportCount) return BadRequestProblem($"At most {MaxImportCount} themes can be imported at once.");

        return Ok(parsed.Select(t => Map(t) with { Id = string.Empty, IsDefault = false, IsBuiltIn = false, CanDelete = true }).ToList());
    }

    [HttpPost("import")]
    [RequestSizeLimit(MaxImportJsonLength + 64 * 1024)]
    [ProducesResponseType(typeof(IReadOnlyList<AdminThemeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<AdminThemeDto>>> Import([FromBody] ImportThemesRequest? request)
    {
        if (request?.Themes is not { Count: > 0 } themes) return BadRequestProblem("Choose at least one theme to import.");
        if (themes.Count > MaxImportCount) return BadRequestProblem($"At most {MaxImportCount} themes can be imported at once.");
        for (var i = 0; i < themes.Count; i++)
        {
            if (Validate(themes[i]) is { } error) return BadRequestProblem($"Theme {i + 1}: {error}");
        }

        var models = themes.Select(t => ToModel(t with { IsDefault = false }, string.Empty)).ToList();
        List<CustomThemeModel> imported;
        await WriteLock.WaitAsync();
        try
        {
            imported = await themeService.ImportThemesFromJsonAsync(themeService.ExportThemesToJson(models), assignNewIds: true);
        }
        finally
        {
            WriteLock.Release();
        }
        logger.LogInformation("Imported {Count} theme(s)", imported.Count);
        return Ok(imported.Select(Map).ToList());
    }

    internal static string? Validate(SaveThemeRequest? request)
    {
        if (request is null) return "A request body is required.";
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) return "Theme name is required.";
        if (name.Length > MaxNameLength) return $"Theme name must be at most {MaxNameLength} characters.";
        if ((request.Description?.Trim().Length ?? 0) > MaxDescriptionLength) return $"Description must be at most {MaxDescriptionLength} characters.";
        if (request.LightPalette is null || request.DarkPalette is null) return "Both palettes are required.";
        return PaletteError(request.LightPalette, "Light") ?? PaletteError(request.DarkPalette, "Dark");
    }

    private static string? PaletteError(ThemePaletteModel palette, string label)
    {
        foreach (var property in ColorProperties)
        {
            var value = property.GetValue(palette) as string;
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (value.Length > MaxColorLength || ThemePaletteModel.NormalizeColor(value).Length == 0)
            {
                return $"{label} palette {property.Name} is not a valid color: {value}";
            }
        }
        return null;
    }

    private static bool HasLowContrastOverrides(ThemePaletteModel raw, ThemePaletteDto resolved) =>
        IsLowContrast(raw.PrimaryContrastText, resolved.Primary)
        || IsLowContrast(raw.SecondaryContrastText, resolved.Secondary)
        || IsLowContrast(raw.TertiaryContrastText, resolved.Tertiary)
        || IsLowContrast(raw.InfoContrastText, resolved.Info)
        || IsLowContrast(raw.SuccessContrastText, resolved.Success)
        || IsLowContrast(raw.WarningContrastText, resolved.Warning)
        || IsLowContrast(raw.ErrorContrastText, resolved.Error)
        || IsLowContrast(raw.DarkContrastText, resolved.Dark);

    private static bool IsLowContrast(string? overrideColor, string? background) =>
        !string.IsNullOrWhiteSpace(overrideColor)
        && ThemePaletteModel.GetContrastRatio(overrideColor, background) < MinimumContrastRatio;

    private static CustomThemeModel ToModel(SaveThemeRequest request, string id)
    {
        var model = new CustomThemeModel
        {
            Id = id,
            Name = request.Name?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            IsDefault = request.IsDefault,
            IsEnabled = request.IsDefault || request.IsEnabled,
            LightPalette = ClonePalette(request.LightPalette!),
            DarkPalette = ClonePalette(request.DarkPalette!),
        };
        return model;
    }

    private static ThemePaletteModel ClonePalette(ThemePaletteModel source)
    {
        var copy = new ThemePaletteModel();
        foreach (var property in ColorProperties)
        {
            var value = (property.GetValue(source) as string)?.Trim();
            property.SetValue(copy, string.IsNullOrEmpty(value) ? null : value);
        }
        return copy;
    }

    private static bool CanDelete(CustomThemeModel theme) =>
        !theme.IsDefault && !string.Equals(theme.Id, PresetThemes.DefaultThemeId, StringComparison.OrdinalIgnoreCase);

    private static AdminThemeDto Map(CustomThemeModel theme) => new(
        theme.Id,
        theme.Name,
        theme.Description,
        theme.IsDefault,
        theme.IsBuiltIn,
        theme.IsEnabled,
        CanDelete(theme),
        theme.LightPalette,
        theme.DarkPalette);

    internal static string SafeFileName(string? name)
    {
        var safe = string.Concat((name ?? string.Empty).Select(c => char.IsLetterOrDigit(c) ? c : '_')).Trim('_');
        return string.IsNullOrWhiteSpace(safe) ? "custom_theme" : Truncate(safe, 80);
    }

    private static string Truncate(string value, int max) => value.Length > max ? value[..max] : value;

    private FileContentResult JsonFile(string json, string fileName) =>
        File(Encoding.UTF8.GetBytes(json), "application/json", fileName);

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult ConflictProblem(string detail) =>
        Problem(title: "Conflict", detail: detail, statusCode: StatusCodes.Status409Conflict);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Theme not found", detail: "That theme no longer exists.", statusCode: StatusCodes.Status404NotFound);
}
