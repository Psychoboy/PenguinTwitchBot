using System.Security.Claims;
using System.Text.Json;
using PenguinTwitchBot.Models.Themes;

namespace PenguinTwitchBot.Services;

public sealed record ResolvedThemeState(
    CustomThemeModel Theme,
    bool IsDarkMode,
    IReadOnlyList<CustomThemeModel> AvailableThemes);

public interface IThemePreferenceResolver
{
    Task<ResolvedThemeState> ResolveAsync(HttpContext httpContext, CancellationToken cancellationToken = default);
    void WritePreferenceCookie(HttpResponse response, string themeId, bool isDarkMode);
    string? GetUserId(ClaimsPrincipal? user);
}

public sealed class ThemePreferenceResolver(
    ICustomThemeService customThemeService,
    IUserThemePreferenceService userThemePreferenceService) : IThemePreferenceResolver
{
    public const string PreferenceCookieName = "penguin_theme_pref";
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResolvedThemeState> ResolveAsync(HttpContext httpContext, CancellationToken cancellationToken = default)
    {
        var allThemes = await customThemeService.GetThemesAsync();
        var availableThemes = allThemes.Where(t => t.IsEnabled).ToList();
        if (availableThemes.Count == 0)
        {
            availableThemes = allThemes;
        }

        var defaultTheme = availableThemes.FirstOrDefault(t => t.IsDefault)
            ?? availableThemes.FirstOrDefault()
            ?? customThemeService.GetDefaultTheme();

        var isDarkMode = true;
        var resolvedTheme = defaultTheme;

        // 1. Cookie preference (matches _Host.cshtml & UserThemeService)
        if (httpContext.Request.Cookies.TryGetValue(PreferenceCookieName, out var rawCookie) &&
            !string.IsNullOrWhiteSpace(rawCookie))
        {
            var cookiePref = TryParsePreference(rawCookie);
            if (cookiePref != null)
            {
                isDarkMode = cookiePref.IsDarkMode;
                var matched = FindTheme(availableThemes, cookiePref.ThemeId);
                if (matched != null)
                {
                    resolvedTheme = matched;
                }
            }
        }

        // 2. Authenticated user DB preference takes precedence if present
        var userId = GetUserId(httpContext.User);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var dbPref = await userThemePreferenceService.GetPreferenceAsync(userId);
            if (dbPref != null)
            {
                isDarkMode = dbPref.IsDarkMode;
                var matched = FindTheme(availableThemes, dbPref.ThemeId);
                if (matched != null)
                {
                    resolvedTheme = matched;
                }
            }
        }

        return new ResolvedThemeState(resolvedTheme, isDarkMode, availableThemes);
    }

    public void WritePreferenceCookie(HttpResponse response, string themeId, bool isDarkMode)
    {
        var json = JsonSerializer.Serialize(new UserThemePreference
        {
            ThemeId = themeId,
            IsDarkMode = isDarkMode
        }, WebJsonOptions);

        response.Cookies.Append(PreferenceCookieName, Uri.EscapeDataString(json), new CookieOptions
        {
            Path = "/",
            MaxAge = TimeSpan.FromDays(365),
            SameSite = SameSiteMode.Lax,
            HttpOnly = false
        });
    }

    public string? GetUserId(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        return user.FindFirst("UserId")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    private static UserThemePreference? TryParsePreference(string rawCookie)
    {
        try
        {
            var decoded = rawCookie.Contains('%') ? Uri.UnescapeDataString(rawCookie) : rawCookie;
            return JsonSerializer.Deserialize<UserThemePreference>(decoded, WebJsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static CustomThemeModel? FindTheme(IReadOnlyList<CustomThemeModel> themes, string? themeId)
    {
        if (string.IsNullOrWhiteSpace(themeId))
        {
            return null;
        }

        return themes.FirstOrDefault(t => string.Equals(t.Id, themeId, StringComparison.OrdinalIgnoreCase));
    }
}
