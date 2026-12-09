using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class ThemesController(
    ICustomThemeService customThemeService,
    IUserThemePreferenceService userThemePreferenceService,
    IThemePreferenceResolver themePreferenceResolver) : ControllerBase
{
    [HttpGet("themes")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ThemesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ThemesResponseDto>> GetThemes(CancellationToken cancellationToken)
    {
        var allThemes = await customThemeService.GetThemesAsync();
        var enabled = allThemes.Where(t => t.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            enabled = allThemes;
        }

        var defaultTheme = enabled.FirstOrDefault(t => t.IsDefault)
            ?? enabled.FirstOrDefault()
            ?? customThemeService.GetDefaultTheme();

        var items = enabled.Select(ThemeSummaryDto.FromModel).ToList();
        return Ok(new ThemesResponseDto(items, items.Count, defaultTheme.Id));
    }

    [HttpGet("themes/{id}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ThemeSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ThemeSummaryDto>> GetThemeById(string id, CancellationToken cancellationToken)
    {
        var theme = await customThemeService.GetThemeByIdAsync(id);
        if (theme == null || !theme.IsEnabled)
        {
            return Problem(
                title: "Theme not found",
                detail: $"No enabled theme was found with id '{id}'.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(ThemeSummaryDto.FromModel(theme));
    }

    [HttpGet("users/me/theme-preference")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ThemePreferenceDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ThemePreferenceDto>> GetMyThemePreference(CancellationToken cancellationToken)
    {
        var resolved = await themePreferenceResolver.ResolveAsync(HttpContext, cancellationToken);
        return Ok(new ThemePreferenceDto(resolved.Theme.Id, resolved.IsDarkMode));
    }

    [HttpPut("users/me/theme-preference")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ThemePreferenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ThemePreferenceDto>> UpdateMyThemePreference(
        [FromBody] UpdateThemePreferenceRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ThemeId))
        {
            return Problem(
                title: "Invalid theme preference",
                detail: "A non-empty themeId is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var allThemes = await customThemeService.GetThemesAsync();
        var availableThemes = allThemes.Where(t => t.IsEnabled).ToList();
        if (availableThemes.Count == 0)
        {
            availableThemes = allThemes;
        }

        var matched = availableThemes.FirstOrDefault(t =>
            string.Equals(t.Id, request.ThemeId, StringComparison.OrdinalIgnoreCase));

        if (matched == null)
        {
            return Problem(
                title: "Theme not found",
                detail: $"No enabled theme was found with id '{request.ThemeId}'.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var userId = User.GetTwitchUserId();
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var saved = await userThemePreferenceService.SavePreferenceAsync(userId, matched.Id, request.IsDarkMode);
            if (!saved)
            {
                return Problem(
                    title: "Failed to save theme preference",
                    detail: "Unable to persist your theme preference. Please try again.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        themePreferenceResolver.WritePreferenceCookie(Response, matched.Id, request.IsDarkMode);

        return Ok(new ThemePreferenceDto(matched.Id, request.IsDarkMode));
    }
}
