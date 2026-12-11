using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Services.WebSessions;
using PenguinTwitchBot.Helpers;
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
    IThemePreferenceResolver themePreferenceResolver,
    ISessionRevocationService sessionRevocationService,
    IVersionCheckService versionCheckService,
    ISpaBuildVersionProvider spaBuildVersionProvider) : ControllerBase
{
    private const string DefaultGitHubUrl = "https://github.com/Psychoboy/PenguinTwitchBot";
    internal const string DefaultApplicationTitle = "Penguin Twitch Bot";
    internal const string DefaultStarCitizenReferralUrl = "https://www.robertsspaceindustries.com/enlist?referral=STAR-6564-JQ7N";

    [HttpGet("bootstrap")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AppBootstrapDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AppBootstrapDto>> GetBootstrap(CancellationToken cancellationToken)
    {
        var resolvedTheme = await themePreferenceResolver.ResolveAsync(HttpContext, cancellationToken);
        var applicationTitle = configuration["ApplicationTitle"];
        if (string.IsNullOrWhiteSpace(applicationTitle))
        {
            applicationTitle = DefaultApplicationTitle;
        }

        var isAuthenticated = User.Identity?.IsAuthenticated == true;
        var userId = User.GetTwitchUserId();
        var username = isAuthenticated
            ? User.FindFirst("DisplayName")?.Value
              ?? User.Identity?.Name
              ?? User.FindFirst(ClaimTypes.Name)?.Value
            : null;
        var avatarUrl = isAuthenticated
            ? User.FindFirst("ProfilePicture")?.Value
            : null;
        var roles = isAuthenticated
            ? User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

        var isStreamer = roles.Any(r => r.Equals("Streamer", StringComparison.OrdinalIgnoreCase));
        var sessionRevoked = isAuthenticated && sessionRevocationService.IsRevoked(User);
        var upgradeAvailable = isStreamer &&
                               featureRuntimeCoordinator.IsEnabled(FeatureKeys.VersionCheck) &&
                               !versionCheckService.IsUpToDate &&
                               !string.IsNullOrWhiteSpace(versionCheckService.LatestVersion);

        var starCitizenReferralUrl = configuration["SupportLinks:StarCitizenReferral"];
        if (string.IsNullOrWhiteSpace(starCitizenReferralUrl))
        {
            starCitizenReferralUrl = DefaultStarCitizenReferralUrl;
        }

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
            SessionRevoked: sessionRevoked,
            CurrentVersion: versionCheckService.CurrentVersion ?? "0.0.0",
            FrontendBuildId: spaBuildVersionProvider.GetBuildId(),
            UpgradeAvailable: upgradeAvailable,
            SupportLinks: new SupportLinksDto(DefaultGitHubUrl, starCitizenReferralUrl),
            User: new BootstrapUserDto(isAuthenticated, userId, username, avatarUrl, roles),
            Features: features,
            ThemePreference: new ThemePreferenceDto(resolvedTheme.Theme.Id, resolvedTheme.IsDarkMode));

        return Ok(dto);
    }
}
