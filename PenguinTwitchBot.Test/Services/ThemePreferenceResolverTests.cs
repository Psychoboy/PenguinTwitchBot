using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;
using DbUserThemePreference = PenguinTwitchBot.Database.Bot.Models.Themes.UserThemePreference;

namespace PenguinTwitchBot.Test.Services;

public class ThemePreferenceResolverTests
{
    [Fact]
    public async Task ResolveAsync_UsesCookiePreferenceForAnonymousUser()
    {
        var defaultTheme = new CustomThemeModel { Id = "default", Name = "Default", IsDefault = true, IsEnabled = true };
        var oceanTheme = new CustomThemeModel { Id = "ocean", Name = "Ocean", IsEnabled = true };

        var customThemes = Substitute.For<ICustomThemeService>();
        customThemes.GetThemesAsync().Returns([defaultTheme, oceanTheme]);
        customThemes.GetDefaultTheme().Returns(defaultTheme);

        var prefService = Substitute.For<IUserThemePreferenceService>();
        var resolver = new ThemePreferenceResolver(customThemes, prefService);

        var httpContext = new DefaultHttpContext();
        var cookieJson = Uri.EscapeDataString("{\"themeId\":\"ocean\",\"isDarkMode\":false}");
        httpContext.Request.Headers.Cookie = $"{ThemePreferenceResolver.PreferenceCookieName}={cookieJson}";

        var resolved = await resolver.ResolveAsync(httpContext);

        Assert.Equal("ocean", resolved.Theme.Id);
        Assert.False(resolved.IsDarkMode);
    }

    [Fact]
    public async Task ResolveAsync_PrefersDatabasePreferenceForAuthenticatedUser()
    {
        var defaultTheme = new CustomThemeModel { Id = "default", Name = "Default", IsDefault = true, IsEnabled = true };
        var oceanTheme = new CustomThemeModel { Id = "ocean", Name = "Ocean", IsEnabled = true };
        var forestTheme = new CustomThemeModel { Id = "forest", Name = "Forest", IsEnabled = true };

        var customThemes = Substitute.For<ICustomThemeService>();
        customThemes.GetThemesAsync().Returns([defaultTheme, oceanTheme, forestTheme]);
        customThemes.GetDefaultTheme().Returns(defaultTheme);

        var prefService = Substitute.For<IUserThemePreferenceService>();
        prefService.GetPreferenceAsync("user-7").Returns(new DbUserThemePreference
        {
            UserId = "user-7",
            ThemeId = "forest",
            IsDarkMode = false
        });

        var resolver = new ThemePreferenceResolver(customThemes, prefService);

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("UserId", "user-7")], "Cookies"))
        };
        var cookieJson = Uri.EscapeDataString("{\"themeId\":\"ocean\",\"isDarkMode\":true}");
        httpContext.Request.Headers.Cookie = $"{ThemePreferenceResolver.PreferenceCookieName}={cookieJson}";

        var resolved = await resolver.ResolveAsync(httpContext);

        Assert.Equal("forest", resolved.Theme.Id);
        Assert.False(resolved.IsDarkMode);
    }

    [Fact]
    public void WritePreferenceCookie_AppendsEncodedPreferenceCookie()
    {
        var customThemes = Substitute.For<ICustomThemeService>();
        var prefService = Substitute.For<IUserThemePreferenceService>();
        var resolver = new ThemePreferenceResolver(customThemes, prefService);

        var httpContext = new DefaultHttpContext();
        resolver.WritePreferenceCookie(httpContext.Response, "ocean", false);

        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Contains($"{ThemePreferenceResolver.PreferenceCookieName}=", setCookie);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https", true)]
    [InlineData("http", false)]
    public void WritePreferenceCookie_MarksCookieSecureOnlyOverHttps(string scheme, bool expectSecure)
    {
        var resolver = new ThemePreferenceResolver(Substitute.For<ICustomThemeService>(), Substitute.For<IUserThemePreferenceService>());
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = scheme;

        resolver.WritePreferenceCookie(httpContext.Response, "ocean", false);

        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Equal(expectSecure, setCookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }
}
