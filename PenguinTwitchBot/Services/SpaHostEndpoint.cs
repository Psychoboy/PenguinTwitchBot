using System.Text;

namespace PenguinTwitchBot.Services;

public static class SpaHostEndpoint
{
    private const string MissingBundleHtml = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>Penguin Twitch Bot - Frontend Not Built</title>
          <style>
            body { font-family: Roboto, system-ui, sans-serif; margin: 2rem; background: var(--ptb-background, #1a1a27); color: var(--ptb-text-primary, #eee); }
            code { background: rgba(128,128,128,0.2); padding: 0.15rem 0.4rem; border-radius: 4px; }
          </style>
        </head>
        <body>
          <h1>Frontend bundle not found</h1>
          <p>Build the frontend in <code>PenguinTwitchBot.Web</code> with <code>npm run build</code>, or run the Vite dev server with <code>npm run dev</code>.</p>
          <p><a href="/" style="color: var(--ptb-primary, #776be7);">Return to Home</a></p>
        </body>
        </html>
        """;

    public static readonly string[] SpaRoutes =
    [
        "/commands",
        "/acommands",
        "/quotes",
        "/leaderboards",
        "/songrequests",
        "/giveaway",
        "/play",
        "/fishing/leaderboard",
        "/fishing/tournaments",
        "/fishing/help",
        "/fishing/shop",
        "/fishing/inventory",
        "/fishing/admin",
        "/fishing/balance-analysis",
        "/fishing/imageprocessing",
        "/music",
        "/playlists",
        "/bannedsongs",
        "/songcooldowns",
        "/musicplayer",
        "/overlay/editor",
        "/overlay/fireworks-queue",
        "/overlay/timer",
        "/overlay/credits",
        "/giveaway/draw",
        "/giveaway/settings",
        "/giveaway/history",
        "/giveaway/exclusions",
        "/wheelspin",
        "/commands/default",
        "/commands/aliases",
        "/commands/external",
        "/actions/commands",
        "/actions/keywords",
        "/keywords",
        "/actions/audiocommands",
        "/commands/cooldowns",
        "/actions/timers",
        "/actions/counters",
        "/actions/globalvariables",
        "/actions/queues",
        "/actions/history",
        "/actions/manage",
        "/tools/media",
        "/games",
        "/games/chat-settings",
        "/games/raffles",
        "/games/themes",
        "/games/parachute",
        "/games/plinko",
        "/games/balloon",
        "/games/curling",
        "/games/golf",
        "/games/racing",
        "/games/ufoclaw",
        "/games/starship",
        "/raidhistory",
        "/community/auto-shoutouts",
        "/blacklist",
        "/settings/channel-points",
        "/voices",
        "/community/viewers",
        "/community/viewers/edit",
        "/community/subscribers",
        "/community/connected-viewers",
        "/community/known-bots",
        "/community/quotes",
        "/settings/points",
        "/settings/loyalty-bonuses",
        "/settings/raidrewards",
        "/settings/announcements",
        "/obs/connections",
        "/tools/followers",
        "/settings/websockets",
        "/validation-status",
        "/backups",
        "/settings/updates",
        "/settings/bot-auth",
        "/settings/integrations",
        "/settings/app",
        "/settings/themes"
    ];

    public static readonly string[] SpaGuidRoutePrefixes =
    [
        "/viewplaylist/",
        "/blacklist/"
    ];

    public static bool IsSpaRoute(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var trimmed = path.Trim();
        var queryIndex = trimmed.IndexOfAny(['?', '#']);
        if (queryIndex >= 0)
        {
            trimmed = trimmed[..queryIndex];
        }

        var normalized = "/" + trimmed.Trim('/');
        return SpaRoutes.Any(r => string.Equals(r, normalized, StringComparison.OrdinalIgnoreCase))
            || SpaGuidRoutePrefixes.Any(p =>
                normalized.StartsWith(p, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(normalized[p.Length..], out _));
    }

    public static IEndpointRouteBuilder MapSpaEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var route in SpaRoutes)
        {
            endpoints.MapGet(route, ServeSpaAsync).AllowAnonymous();
        }
        foreach (var prefix in SpaGuidRoutePrefixes)
        {
            endpoints.MapGet(prefix + "{id:guid}", ServeSpaAsync).AllowAnonymous();
        }
        return endpoints;
    }

    internal static async Task<IResult> ServeSpaAsync(
        HttpContext httpContext,
        IWebHostEnvironment environment,
        IThemePreferenceResolver themePreferenceResolver,
        IThemeCssGenerator themeCssGenerator,
        CancellationToken cancellationToken)
    {
        var resolved = await themePreferenceResolver.ResolveAsync(httpContext, cancellationToken);
        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var indexPath = Path.Combine(webRoot, "app", "index.html");

        httpContext.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";

        if (!File.Exists(indexPath))
        {
            var fallbackHtml = themeCssGenerator.InjectThemeIntoHtml(MissingBundleHtml, resolved.Theme, resolved.IsDarkMode);
            return Results.Content(fallbackHtml, "text/html; charset=utf-8", Encoding.UTF8, StatusCodes.Status503ServiceUnavailable);
        }

        var rawHtml = await File.ReadAllTextAsync(indexPath, Encoding.UTF8, cancellationToken);
        var themedHtml = themeCssGenerator.InjectThemeIntoHtml(rawHtml, resolved.Theme, resolved.IsDarkMode);
        return Results.Content(themedHtml, "text/html; charset=utf-8", Encoding.UTF8, StatusCodes.Status200OK);
    }
}
