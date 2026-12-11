using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Services.WebSessions;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class AppBootstrapControllerTests
{
    [Fact]
    public async Task GetBootstrap_ReturnsResolvedShellMetadataForAuthenticatedStreamer()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ApplicationTitle"] = "My Channel Bot"
            })
            .Build();

        var backbone = Substitute.For<IServiceBackbone>();
        backbone.IsOnline.Returns(true);

        var twitchService = Substitute.For<ITwitchService>();
        twitchService.GetStatus().Returns(TwitchServiceStatus.Connected);

        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.IsEnabled(FeatureKeys.VersionCheck).Returns(true);
        features.GetFeatures().Returns(
        [
            new RuntimeFeatureState(FeatureKeys.Fishing, "Fishing", "Games", false, true, true),
            new RuntimeFeatureState(FeatureKeys.MusicPlayer, "Music", "Music", false, false, false)
        ]);

        var theme = new CustomThemeModel { Id = "default", Name = "Default", IsEnabled = true };
        var resolver = Substitute.For<IThemePreferenceResolver>();
        resolver.ResolveAsync(Arg.Any<HttpContext>(), Arg.Any<CancellationToken>())
            .Returns(new ResolvedThemeState(theme, true, [theme]));

        var revocation = Substitute.For<ISessionRevocationService>();
        revocation.IsRevoked("12345", Arg.Any<DateTimeOffset?>()).Returns(false);

        var versionCheck = Substitute.For<IVersionCheckService>();
        versionCheck.CurrentVersion.Returns("1.2.3");
        versionCheck.LatestVersion.Returns("1.3.0");
        versionCheck.IsUpToDate.Returns(false);

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("UserId", "12345"),
                    new Claim("DisplayName", "TestStreamer"),
                    new Claim("ProfilePicture", "https://example.com/avatar.png"),
                    new Claim(ClaimTypes.Role, "Streamer")
                ],
                "Cookies"))
        };

        var buildVersion = Substitute.For<ISpaBuildVersionProvider>();
        buildVersion.GetBuildId().Returns("abc123");

        var controller = new AppBootstrapController(
            config, backbone, twitchService, features, resolver, revocation, versionCheck, buildVersion)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = await controller.GetBootstrap(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<AppBootstrapDto>(ok.Value);
        Assert.Equal("My Channel Bot", dto.ApplicationTitle);
        Assert.Equal("abc123", dto.FrontendBuildId);
        Assert.True(dto.StreamOnline);
        Assert.Equal("Connected", dto.TwitchServiceStatus);
        Assert.False(dto.SessionRevoked);
        Assert.Equal("1.2.3", dto.CurrentVersion);
        Assert.True(dto.UpgradeAvailable);
        Assert.True(dto.User.IsAuthenticated);
        Assert.Equal("12345", dto.User.UserId);
        Assert.Equal("TestStreamer", dto.User.Username);
        Assert.Equal("https://example.com/avatar.png", dto.User.AvatarUrl);
        Assert.Contains("Streamer", dto.User.Roles);
        Assert.True(dto.Features[FeatureKeys.Fishing]);
        Assert.False(dto.Features[FeatureKeys.MusicPlayer]);
        Assert.Equal("default", dto.ThemePreference.ThemeId);
        Assert.True(dto.ThemePreference.IsDarkMode);
    }

    [Fact]
    public async Task GetBootstrap_UsesDefaultTitleAndAnonymousUserWhenUnauthenticated()
    {
        var config = new ConfigurationBuilder().Build();
        var backbone = Substitute.For<IServiceBackbone>();
        var twitchService = Substitute.For<ITwitchService>();
        var features = Substitute.For<IFeatureRuntimeCoordinator>();
        features.GetFeatures().Returns([]);

        var theme = new CustomThemeModel { Id = "default", Name = "Default", IsEnabled = true };
        var resolver = Substitute.For<IThemePreferenceResolver>();
        resolver.ResolveAsync(Arg.Any<HttpContext>(), Arg.Any<CancellationToken>())
            .Returns(new ResolvedThemeState(theme, false, [theme]));

        var revocation = Substitute.For<ISessionRevocationService>();
        var versionCheck = Substitute.For<IVersionCheckService>();
        versionCheck.CurrentVersion.Returns("1.0.0");
        versionCheck.IsUpToDate.Returns(true);

        var controller = new AppBootstrapController(
            config, backbone, twitchService, features, resolver, revocation, versionCheck, Substitute.For<ISpaBuildVersionProvider>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetBootstrap(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<AppBootstrapDto>(ok.Value);
        Assert.Equal("Penguin Twitch Bot", dto.ApplicationTitle);
        Assert.False(dto.User.IsAuthenticated);
        Assert.Null(dto.User.UserId);
        Assert.Null(dto.User.AvatarUrl);
        Assert.Empty(dto.User.Roles);
        Assert.False(dto.UpgradeAvailable);
        Assert.False(dto.ThemePreference.IsDarkMode);
    }
}
