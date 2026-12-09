using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/app")]
[Produces("application/json")]
public sealed class AppBootstrapController(
    IConfiguration configuration,
    IServiceBackbone serviceBackbone,
    ITwitchService twitchService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IThemePreferenceResolver themePreferenceResolver) : ControllerBase
{
    [HttpGet("bootstrap")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AppBootstrapDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AppBootstrapDto>> GetBootstrap(CancellationToken cancellationToken)
    {
        var resolvedTheme = await themePreferenceResolver.ResolveAsync(HttpContext, cancellationToken);
        var applicationTitle = configuration["ApplicationTitle"];
        if (string.IsNullOrWhiteSpace(applicationTitle))
        {
            applicationTitle = "Penguin Twitch Bot";
        }

        var isAuthenticated = User.Identity?.IsAuthenticated == true;
        var userId = themePreferenceResolver.GetUserId(User);
        var username = isAuthenticated
            ? User.FindFirst("DisplayName")?.Value
              ?? User.Identity?.Name
              ?? User.FindFirst(ClaimTypes.Name)?.Value
            : null;
        var roles = isAuthenticated
            ? User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

        var features = featureRuntimeCoordinator
            .GetFeatures()
            .GroupBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.First().IsEnabled,
                StringComparer.OrdinalIgnoreCase);

        var dto = new AppBootstrapDto(
            ApplicationTitle: applicationTitle,
            StreamOnline: serviceBackbone.IsOnline,
            TwitchServiceStatus: twitchService.GetStatus().ToString(),
            User: new BootstrapUserDto(isAuthenticated, userId, username, roles),
            Features: features,
            ThemePreference: new ThemePreferenceDto(resolvedTheme.Theme.Id, resolvedTheme.IsDarkMode));

        return Ok(dto);
    }
}
