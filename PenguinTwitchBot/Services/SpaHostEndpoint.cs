using System.Text;
using Microsoft.AspNetCore.Diagnostics;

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
        "/",
        "/getting-started",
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
        "/overlay/emote-effects",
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
        "/games/golf",
        "/games/racing",
        "/games/platform",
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
        "/tools/analytics",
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

    public static readonly IReadOnlyDictionary<string, string> LegacyRedirects =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["/defaultcommands"] = "/commands/default",
            ["/aliases"] = "/commands/aliases",
            ["/externalcommands"] = "/commands/external",
            ["/command-cooldowns"] = "/commands/cooldowns",
            ["/audiocommands"] = "/actions/audiocommands",
            ["/viewers"] = "/community/viewers",
            ["/viewers/edit"] = "/community/viewers/edit",
            ["/connectedviewers"] = "/community/connected-viewers",
            ["/knownbots"] = "/community/known-bots",
            ["/autoshoutouts"] = "/community/auto-shoutouts",
            ["/botauth"] = "/settings/bot-auth",
            ["/updatesandlogs"] = "/settings/updates",
            ["/pointsettings"] = "/settings/points",
            ["/gamesettings"] = "/games",
            ["/settings/games"] = "/games",
            ["/twitcheventsettings"] = "/settings/loyalty-bonuses",
            ["/redeems"] = "/settings/channel-points",
            ["/viewergiveaway"] = "/giveaway",
            ["/giveawaysettings"] = "/giveaway/settings",
            ["/giveawayhistory"] = "/giveaway/history",
            ["/giveawaybots"] = "/giveaway/exclusions",
            ["/giveaway/manage"] = "/giveaway/draw",
            ["/timergroups"] = "/actions/timers",
        };

    // Old Blazor edit pages; the SPA edits these in modals on the list page.
    public static readonly IReadOnlyDictionary<string, string> LegacyGuidRedirects =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["/defaultcommands/"] = "/commands/default",
            ["/commands/default/"] = "/commands/default",
            ["/aliases/"] = "/commands/aliases",
            ["/commands/aliases/"] = "/commands/aliases",
            ["/autoshoutouts/"] = "/community/auto-shoutouts",
            ["/community/auto-shoutouts/"] = "/community/auto-shoutouts",
            ["/audiocommands/"] = "/actions/audiocommands?commandId={id}",
        };

    public static string? GetLegacyRedirect(string? path, string? queryString = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var normalized = "/" + path.Trim().Trim('/');
        string? target = null;
        if (LegacyRedirects.TryGetValue(normalized, out var exact))
        {
            target = exact;
        }
        else
        {
            foreach (var (prefix, destination) in LegacyGuidRedirects)
            {
                if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && Guid.TryParse(normalized[prefix.Length..], out var id))
                {
                    target = destination.Replace("{id}", id.ToString(), StringComparison.Ordinal);
                    break;
                }
            }
        }

        if (target is null)
        {
            return null;
        }

        var query = queryString?.TrimStart('?');
        if (string.IsNullOrEmpty(query))
        {
            return target;
        }

        return target + (target.Contains('?') ? "&" : "?") + query;
    }

    internal static int ResolveFallbackStatusCode(HttpContext httpContext)
    {
        if (httpContext.Features.Get<IExceptionHandlerFeature>() is not null)
        {
            return StatusCodes.Status500InternalServerError;
        }

        if (httpContext.Features.Get<IStatusCodeReExecuteFeature>() is { } reExecute)
        {
            return reExecute.OriginalStatusCode;
        }

        return IsSpaRoute(httpContext.Request.Path) ? StatusCodes.Status200OK : StatusCodes.Status404NotFound;
    }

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
        foreach (var route in LegacyRedirects.Keys)
        {
            endpoints.MapGet(route, RedirectLegacy).AllowAnonymous();
        }
        foreach (var prefix in LegacyGuidRedirects.Keys)
        {
            endpoints.MapGet(prefix + "{id:guid}", RedirectLegacy).AllowAnonymous();
        }
        return endpoints;
    }

    public static IEndpointRouteBuilder MapSpaFallback(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapFallback("/api/{**path}", () => Results.Problem(
            title: "Not found",
            detail: "No API endpoint matches this path.",
            statusCode: StatusCodes.Status404NotFound)).AllowAnonymous();
        endpoints.MapFallback(ServeSpaFallbackAsync).AllowAnonymous();
        return endpoints;
    }

    private static IResult RedirectLegacy(HttpContext httpContext)
    {
        var target = GetLegacyRedirect(httpContext.Request.Path, httpContext.Request.QueryString.Value) ?? "/";
        return Results.Redirect(target);
    }

    private static Task<IResult> ServeSpaFallbackAsync(
        HttpContext httpContext,
        IWebHostEnvironment environment,
        IThemePreferenceResolver themePreferenceResolver,
        IThemeCssGenerator themeCssGenerator,
        ISpaBuildVersionProvider buildVersionProvider,
        CancellationToken cancellationToken) =>
        ServeSpaCoreAsync(httpContext, environment, themePreferenceResolver, themeCssGenerator, buildVersionProvider, ResolveFallbackStatusCode(httpContext), cancellationToken);

    internal static Task<IResult> ServeSpaAsync(
        HttpContext httpContext,
        IWebHostEnvironment environment,
        IThemePreferenceResolver themePreferenceResolver,
        IThemeCssGenerator themeCssGenerator,
        ISpaBuildVersionProvider buildVersionProvider,
        CancellationToken cancellationToken) =>
        ServeSpaCoreAsync(httpContext, environment, themePreferenceResolver, themeCssGenerator, buildVersionProvider, StatusCodes.Status200OK, cancellationToken);

    private static async Task<IResult> ServeSpaCoreAsync(
        HttpContext httpContext,
        IWebHostEnvironment environment,
        IThemePreferenceResolver themePreferenceResolver,
        IThemeCssGenerator themeCssGenerator,
        ISpaBuildVersionProvider buildVersionProvider,
        int statusCode,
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
        var themedHtml = InjectBuildId(
            themeCssGenerator.InjectThemeIntoHtml(rawHtml, resolved.Theme, resolved.IsDarkMode),
            buildVersionProvider.GetBuildId());
        return Results.Content(themedHtml, "text/html; charset=utf-8", Encoding.UTF8, statusCode);
    }

    internal static string InjectBuildId(string html, string buildId)
    {
        if (string.IsNullOrEmpty(buildId)) return html;
        var index = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (index < 0) return html;
        var meta = $"<meta name=\"ptb-build-id\" content=\"{System.Net.WebUtility.HtmlEncode(buildId)}\">";
        return html.Insert(index, meta);
    }
}
