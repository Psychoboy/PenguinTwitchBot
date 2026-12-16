using System.Security.Claims;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.TwitchApi.Auth;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Controllers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using NSubstitute;

namespace PenguinTwitchBot.Test.Controllers;

public class HomeControllerTests
{
    [Fact]
    public void Signin_ShouldReturnTwitchAuthorizeRedirect()
    {
        var (sut, _, _, _) = CreateSut();

        var result = sut.Signin("/dashboard");

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.StartsWith("https://id.twitch.tv/oauth2/authorize?", redirect.Url);
        Assert.Contains("response_type=code", redirect.Url, StringComparison.Ordinal);
        Assert.Contains("client_id=test-client", redirect.Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OAuthRedirect_ShouldReturnRoot_WhenStateIsMissing()
    {
        var (sut, _, _, _) = CreateSut();

        var result = await sut.OAuthRedirect("test-code", "missing-state", null);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/", redirect.Url);
    }

    [Fact]
    public async Task OAuthRedirect_ShouldSignInAndRedirect_WhenStateAndUserAreValid()
    {
        var (sut, authClient, viewerFeature, fakeAuthService) = CreateSut();

        var state = "valid-state";
        SetState(sut, state, "/dashboard");

        authClient.ExchangeCodeAsync("test-client", "test-secret", "test-code", "http://localhost/redirect")
            .Returns(new TwitchAuthTokenResponse
            {
                AccessToken = "access-token",
                RefreshToken = "refresh-token",
                ExpiresIn = 3600
            });

        authClient.GetAuthenticatedUserAsync("test-client", "access-token")
            .Returns(new TwitchAuthenticatedUser
            {
                Id = "1",
                Login = "streamer",
                DisplayName = "Streamer",
                ProfileImageUrl = "https://cdn.example/streamer.png"
            });

        viewerFeature.IsFollowerByUsername("streamer").Returns(true);
        viewerFeature.GetViewerByUserId("1").Returns(new Viewer
        {
            isMod = true,
            isSub = true,
            isVip = true,
            isEditor = true,
        });

        var result = await sut.OAuthRedirect("test-code", state, null);

        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/dashboard", redirect.Url);

        Assert.NotNull(fakeAuthService.LastProperties);
        Assert.True(fakeAuthService.LastProperties!.IsPersistent);
        Assert.NotNull(fakeAuthService.LastPrincipal);
        var claims = fakeAuthService.LastPrincipal!.Claims.ToList();

        Assert.Contains(claims, c => c.Type == ClaimTypes.Name && c.Value == "streamer");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Streamer");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Follower");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Moderator");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Subscriber");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "VIP");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Editor");
        await viewerFeature.Received(1).SaveViewer(Arg.Any<Viewer>());
    }

    [Fact]
    public async Task OAuthRedirect_ShouldCreateViewerAndSignIn_WhenViewerDoesNotExistInDb()
    {
        var (sut, authClient, viewerFeature, fakeAuthService) = CreateSut();

        var state = "new-user-state";
        SetState(sut, state, "/giveaway");

        authClient.ExchangeCodeAsync("test-client", "test-secret", "test-code", "http://localhost/redirect")
            .Returns(new TwitchAuthTokenResponse
            {
                AccessToken = "access-token",
                RefreshToken = "refresh-token",
                ExpiresIn = 3600
            });

        authClient.GetAuthenticatedUserAsync("test-client", "access-token")
            .Returns(new TwitchAuthenticatedUser
            {
                Id = "999",
                Login = "NewViewer",
                DisplayName = "NewViewer",
                ProfileImageUrl = "https://cdn.example/viewer.png"
            });

        viewerFeature.GetViewerByUserId("999").Returns((Viewer?)null);

        var result = await sut.OAuthRedirect("test-code", state, null);

        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/giveaway", redirect.Url);

        await viewerFeature.Received(1).SaveViewer(Arg.Is<Viewer>(v =>
            v.UserId == "999" &&
            v.Username == "newviewer" &&
            v.DisplayName == "NewViewer"));

        Assert.NotNull(fakeAuthService.LastProperties);
        Assert.True(fakeAuthService.LastProperties!.IsPersistent);
        Assert.NotNull(fakeAuthService.LastPrincipal);
        var claims = fakeAuthService.LastPrincipal!.Claims.ToList();
        Assert.Contains(claims, c => c.Type == ClaimTypes.Name && c.Value == "NewViewer");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Viewer");
    }

    private static void SetState(HomeController controller, string state, string redirect)
    {
        var memoryCache = controller.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
        memoryCache.Set(state, new PenguinTwitchBot.Controllers.HomeController.OAuthStateEntry(
            PenguinTwitchBot.Controllers.HomeController.OAuthIntent.User, redirect));
    }

    [Fact]
    public async Task OAuthRedirect_StreamerIntent_ShouldUpdateTokensAndValidateService()
    {
        var (sut, authClient, _, _, twitchService, tempFile) = CreateSutWithTwitchService();

        try
        {
            var state = "streamer-state";
            var memoryCache = sut.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
            memoryCache.Set(state, new HomeController.OAuthStateEntry(
                HomeController.OAuthIntent.Streamer, "/settings/bot-auth"));

            authClient.ExchangeCodeAsync("test-client", "test-secret", "test-code", "http://localhost/redirect")
                .Returns(new TwitchAuthTokenResponse
                {
                    AccessToken = "new-streamer-token",
                    RefreshToken = "new-refresh-token",
                    ExpiresIn = 3600
                });

            var result = await sut.OAuthRedirect("test-code", state, null);

            var redirect = Assert.IsType<RedirectResult>(result);
            Assert.Equal("/settings/bot-auth", redirect.Url);
            twitchService.Received(1).SetAccessToken("new-streamer-token");
            await twitchService.Received(1).ValidateAndRefreshToken();
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData("bot", true, "/settings/bot-auth", false)]
    [InlineData("bot", false, "/settings/bot-auth", true)]
    [InlineData("other", true, "/settings/bot-auth?wrongBotAccount=other", false)]
    public async Task OAuthRedirect_BotIntent_PrefersTheAppTokenAndRejectsOtherAccounts(
        string login, bool appTokenAvailable, string expectedRedirect, bool storesUserToken)
    {
        var (sut, authClient, _, _, _, tempFile) = CreateSutWithTwitchService(out var twitchChatBot);
        try
        {
            sut.HttpContext.RequestServices.GetRequiredService<IMemoryCache>()
                .Set("bot-state", new HomeController.OAuthStateEntry(HomeController.OAuthIntent.Bot));
            authClient.ExchangeCodeAsync("test-client", "test-secret", "test-code", "http://localhost/redirect")
                .Returns(new TwitchAuthTokenResponse { AccessToken = "user-token", RefreshToken = "refresh", ExpiresIn = 14000 });
            authClient.GetAuthenticatedUserAsync("test-client", "user-token")
                .Returns(new TwitchAuthenticatedUser { Id = "2", Login = login, DisplayName = login, ProfileImageUrl = "" });
            twitchChatBot.RefreshAccessToken().Returns(appTokenAvailable);

            var result = await sut.OAuthRedirect("test-code", "bot-state", null);

            Assert.Equal(expectedRedirect, Assert.IsType<RedirectResult>(result).Url);
            Assert.Equal(storesUserToken, (await File.ReadAllTextAsync(tempFile)).Contains("user-token"));
            await twitchChatBot.Received(login == "bot" ? 1 : 0).RefreshAccessToken();
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    private static readonly PenguinTwitchBot.Setup.SetupLogin SetupTicket = new();

    [Fact]
    public async Task SetupLogin_SignsInOnceWithoutStoringTwitchTokens()
    {
        var (sut, _, _, fakeAuthService) = CreateSut();
        var token = SetupTicket.Issue(new TwitchAuthenticatedUser { Id = "1", Login = "streamer", DisplayName = "Streamer", ProfileImageUrl = "" });
        sut.Request.Headers.Cookie = $"{PenguinTwitchBot.Setup.SetupLogin.CookieName}={token}";

        Assert.Equal("/getting-started", Assert.IsType<RedirectResult>(await sut.SetupLogin()).Url);

        Assert.True(fakeAuthService.LastPrincipal!.IsInRole("Streamer"));
        Assert.Empty(fakeAuthService.LastProperties!.GetTokens());
        Assert.Equal("/signin?r=/getting-started", Assert.IsType<RedirectResult>(await sut.SetupLogin()).Url);
    }

    [Fact]
    public void BotSignin_AsksOnlyForBotPermissions()
    {
        var (sut, _, _, _) = CreateSut();

        var url = Assert.IsType<RedirectResult>(sut.BotSignin()).Url;

        Assert.Contains("user:write:chat", url);
        Assert.DoesNotContain("channel:manage:broadcast", url);
    }

    private static (HomeController sut, IAuthClient authClient, IViewerFeature viewerFeature, FakeAuthenticationService fakeAuthService) CreateSut()
    {
        var (sut, authClient, viewerFeature, fakeAuthService, _, _) = CreateSutWithTwitchService();
        return (sut, authClient, viewerFeature, fakeAuthService);
    }

    private static (HomeController sut, IAuthClient authClient, IViewerFeature viewerFeature, FakeAuthenticationService fakeAuthService, ITwitchService twitchService, string tempFile) CreateSutWithTwitchService() =>
        CreateSutWithTwitchService(out _);

    private static (HomeController sut, IAuthClient authClient, IViewerFeature viewerFeature, FakeAuthenticationService fakeAuthService, ITwitchService twitchService, string tempFile) CreateSutWithTwitchService(out ITwitchChatBot twitchChatBot)
    {
        var tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "{}");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["twitchClientId"] = "test-client",
                ["twitchClientSecret"] = "test-secret",
                ["broadcaster"] = "streamer",
                ["botName"] = "bot",
                ["Secrets:SecretsConf"] = tempFile
            })
            .Build();

        var logger = Substitute.For<ILogger<HomeController>>();
        var settingsManager = new SettingsFileManager(Substitute.For<ILogger<SettingsFileManager>>(), config);
        var viewerFeature = Substitute.For<IViewerFeature>();
        twitchChatBot = Substitute.For<ITwitchChatBot>();
        var twitchService = Substitute.For<ITwitchService>();
        var authClient = Substitute.For<IAuthClient>();

        var fakeAuthService = new FakeAuthenticationService();
        var services = new ServiceCollection();
        services.AddSingleton<IMemoryCache>(new MemoryCache(new MemoryCacheOptions()));
        services.AddSingleton<IAuthenticationService>(fakeAuthService);
        var provider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext
        {
            RequestServices = provider
        };
        httpContext.Request.Scheme = "http";
        httpContext.Request.Host = new HostString("localhost");

        var sut = new HomeController(config, logger, settingsManager, viewerFeature, provider.GetRequiredService<IMemoryCache>(), twitchChatBot, twitchService, authClient, setupLogin: SetupTicket)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            }
        };

        var url = new Mock<IUrlHelper>();
        url.Setup(x => x.IsLocalUrl(It.IsAny<string>())).Returns<string>(s => !string.IsNullOrWhiteSpace(s) && s.StartsWith('/'));
        sut.Url = url.Object;

        return (sut, authClient, viewerFeature, fakeAuthService, twitchService, tempFile);
    }

    private sealed class FakeAuthenticationService : IAuthenticationService
    {
        public ClaimsPrincipal? LastPrincipal { get; private set; }
        public AuthenticationProperties? LastProperties { get; private set; }

        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        {
            return Task.CompletedTask;
        }

        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        {
            return Task.CompletedTask;
        }

        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties)
        {
            LastPrincipal = principal;
            LastProperties = properties;
            return Task.CompletedTask;
        }

        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        {
            return Task.CompletedTask;
        }
    }
}
