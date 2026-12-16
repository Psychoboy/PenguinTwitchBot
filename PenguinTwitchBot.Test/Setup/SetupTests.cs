using System.Net;
using System.Net.Http.Json;
using System.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using NSubstitute;
using PenguinTwitchBot.Setup;
using PenguinTwitchBot.TwitchApi.Auth;

namespace PenguinTwitchBot.Test.Setup;

public sealed class SetupTests : IAsyncLifetime
{
    private const string SavedConfig = """
        {
          "botName": "old_bot", "broadcaster": "old_streamer",
          "twitchClientId": "old-client", "twitchClientSecret": "old-secret",
          "twitchAccessToken": "streamer-access", "twitchRefreshToken": "streamer-refresh",
          "twitchBotAccessToken": "bot-app-token", "twitchBotRefreshToken": "",
          "webauth": "keep-me", "somethingElse": { "nested": 5 },
          "TwitchExtension": { "Secret": "extension-secret" },
          "Database": { "Provider": "sqlite" },
          "ConnectionStrings": { "SqliteConnection": "Data Source=Data/mine.sqlite", "PostgresConnection": "" },
          "Discord": { "DiscordServerId": 123456789012345678 }
        }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ptb-setup-{Guid.NewGuid():N}");
    private readonly IAuthClient _auth = Substitute.For<IAuthClient>();
    private readonly List<string> _announcedCodes = [];
    private readonly TaskCompletionSource<SetupOutcome> _finished = new();
    private readonly SetupLogin _login = new();
    private SetupAccess _access = null!;
    private WebApplication? _app;
    private HttpClient _client = null!;

    private string SecretsFile => Path.Combine(_root, "config", "secrets.json");

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_root, "app"));
        File.WriteAllText(Path.Combine(_root, "app", "setup.html"), "setup page");
        _auth.GetAppAccessTokenAsync(default!, default!).ReturnsForAnyArgs("app-token");
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app != null) await _app.DisposeAsync();
        Directory.Delete(_root, true);
    }

    [Fact]
    public async Task FirstRun_SavesEverythingTheBotNeeds()
    {
        await StartAsync();
        Assert.Equal("setup page", await _client.GetStringAsync("/"));

        await PostAsync("twitch-app", new TwitchAppRequest("client", "secret"));
        await SignInAsync(SetupAccount.Streamer, "streamer");
        await SignInAsync(SetupAccount.Bot, "my_bot");
        var completed = await PostAsync("complete", new CompleteRequest("sqlite", "", null));

        var cookie = Assert.Single(completed.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie);
        var ticket = cookie.Split(';')[0].Split('=')[1];
        Assert.Equal("streamer", _login.Redeem(ticket)?.Login);
        Assert.Null(_login.Redeem(ticket));
        Assert.Equal(SetupOutcome.Completed, await _finished.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        var saved = ReadConfig();
        Assert.Equal("client", (string?)saved["twitchClientId"]);
        Assert.Equal("secret", (string?)saved["twitchClientSecret"]);
        Assert.Equal("streamer", (string?)saved["broadcaster"]);
        Assert.Equal("streamer-user-token", (string?)saved["twitchAccessToken"]);
        Assert.Equal("streamer-refresh-token", (string?)saved["twitchRefreshToken"]);
        Assert.Equal("my_bot", (string?)saved["botName"]);
        Assert.Equal("app-token", (string?)saved["twitchBotAccessToken"]);
        Assert.Equal("", (string?)saved["twitchBotRefreshToken"]);
        Assert.Equal("sqlite", (string?)saved["Database"]!["Provider"]);
        Assert.NotEmpty((string)saved["webauth"]!);
    }

    [Fact]
    public async Task FirstRun_StreamerCanBeTheBot()
    {
        await StartAsync();
        await PostAsync("twitch-app", new TwitchAppRequest("client", "secret"));
        await SignInAsync(SetupAccount.Streamer, "streamer");
        await PostAsync("use-streamer-as-bot", new { });
        await PostAsync("complete", new CompleteRequest("sqlite", "", null));

        var saved = ReadConfig();
        Assert.Equal("streamer", (string?)saved["botName"]);
        Assert.Equal("app-token", (string?)saved["twitchBotAccessToken"]);
    }

    [Fact]
    public async Task FirstRun_CannotFinishOrCancelEarly()
    {
        await StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync("complete", new CompleteRequest("sqlite", "", null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync("cancel", new { })).StatusCode);
        Assert.False(File.Exists(SecretsFile));
        Assert.False(_finished.Task.IsCompleted);
    }

    [Fact]
    public async Task Rerun_ChangesOnlyWhatWasEditedAndKeepsABackup()
    {
        await StartAsync(SavedConfig);

        await PostAsync("complete", new CompleteRequest("sqlite", "Data/other.sqlite", null));

        var expected = JObject.Parse(SavedConfig);
        expected["ConnectionStrings"]!["SqliteConnection"] = "Data Source=Data/other.sqlite";
        Assert.True(JToken.DeepEquals(expected, ReadConfig()), ReadConfig().ToString());
        Assert.True(JToken.DeepEquals(JObject.Parse(SavedConfig), JObject.Parse(File.ReadAllText(SecretsFile + ".bak.1"))));
        await _auth.DidNotReceiveWithAnyArgs().GetAppAccessTokenAsync(default!, default!);
    }

    [Theory]
    [InlineData("complete")]
    [InlineData("cancel")]
    public async Task Rerun_WithoutChangesLeavesTheFileAlone(string action)
    {
        await StartAsync(SavedConfig);

        var response = await PostAsync(action, new CompleteRequest("sqlite", "Data/mine.sqlite", null));

        Assert.False(response.Headers.Contains("Set-Cookie"));

        Assert.Equal(SavedConfig, File.ReadAllText(SecretsFile));
        Assert.Equal(action == "cancel" ? SetupOutcome.Cancelled : SetupOutcome.Completed, await _finished.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Theory]
    [InlineData("old-client", "new-secret", "old_streamer")]
    [InlineData("new-client", "new-secret", null)]
    public async Task Rerun_OnlyANewClientIdRequiresSigningInAgain(string clientId, string secret, string? expectedStreamer)
    {
        await StartAsync(SavedConfig);

        var state = await (await PostAsync("twitch-app", new TwitchAppRequest(clientId, secret))).Content.ReadFromJsonAsync<SetupState>();

        Assert.Equal(expectedStreamer, state!.StreamerLogin);
        Assert.Equal(expectedStreamer == null, state.BotLogin == null);
    }

    [Fact]
    public async Task WrongTwitchCredentialsAreExplainedAndNotKept()
    {
        _auth.GetAppAccessTokenAsync("client", "bad").Returns<string>(_ => throw new HttpRequestException("no", null, HttpStatusCode.Forbidden));
        await StartAsync();

        var response = await SendAsync("twitch-app", new TwitchAppRequest("client", "bad"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("did not accept", await response.Content.ReadAsStringAsync());
        Assert.Equal("", (await GetStateAsync()).ClientId);
    }

    [Fact]
    public async Task SignInLinksWorkOnce()
    {
        await StartAsync();
        await PostAsync("twitch-app", new TwitchAppRequest("client", "secret"));
        var callback = await SignInAsync(SetupAccount.Streamer, "streamer");
        await SignInAsync(SetupAccount.Bot, "my_bot");

        await _client.GetAsync(callback);

        Assert.NotNull((await GetStateAsync()).SignInError);
        await _auth.ReceivedWithAnyArgs(2).ExchangeCodeAsync(default!, default!, default!, default!);
    }

    [Theory]
    [InlineData("http", false)]
    [InlineData("https", true)]
    public async Task OtherAddressesNeedHttpsEvenWithTheCode(string scheme, bool allowed)
    {
        await StartAsync(SavedConfig);
        _client.DefaultRequestHeaders.Host = "bot.example";
        _client.DefaultRequestHeaders.Add("X-Forwarded-Proto", scheme);
        _client.DefaultRequestHeaders.Add("Cookie", $"{SetupAccess.CookieName}={_access.SessionToken}");

        var state = await GetStateAsync();
        Assert.Equal(allowed, state.Authorized);
        Assert.Equal(allowed, state.RedirectUriAllowed);
        Assert.Equal(allowed, (await SendAsync("unlock", new UnlockRequest(_access.Code))).IsSuccessStatusCode);
        Assert.Equal(allowed, (await SendAsync("cancel", new { })).IsSuccessStatusCode);
    }

    [Fact]
    public async Task CancelIsRefusedWhileSavingAndAfterwards()
    {
        await StartAsync(SavedConfig);
        await PostAsync("use-streamer-as-bot", new { });
        var token = new TaskCompletionSource<string>();
        _auth.GetAppAccessTokenAsync("old-client", "old-secret").Returns(_ => token.Task);

        var saving = SendAsync("complete", new CompleteRequest("sqlite", null, null));
        await WaitForAppTokenRequestAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync("cancel", new { })).StatusCode);
        token.SetResult("new-app-token");

        Assert.True((await saving).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync("cancel", new { })).StatusCode);
        Assert.Equal(SetupOutcome.Completed, await _finished.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("old_streamer", (string?)ReadConfig()["botName"]);
    }

    [Fact]
    public async Task SetupCanBeCancelledAfterAFailedSave()
    {
        await StartAsync(SavedConfig);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync("complete", new CompleteRequest("postgres", null, "not a connection string"))).StatusCode);
        await PostAsync("cancel", new { });

        Assert.Equal(SavedConfig, File.ReadAllText(SecretsFile));
    }

    [Fact]
    public async Task ASignInFromThePreviousTwitchAppIsIgnored()
    {
        await StartAsync();
        await PostAsync("twitch-app", new TwitchAppRequest("client", "secret"));
        var tokens = new TaskCompletionSource<TwitchAuthTokenResponse?>();
        var exchanging = new TaskCompletionSource();
        _auth.ExchangeCodeAsync("client", "secret", "slow", Arg.Any<string>()).Returns(_ =>
        {
            exchanging.SetResult();
            return tokens.Task;
        });
        _auth.GetAuthenticatedUserAsync(default!, default!).ReturnsForAnyArgs(
            new TwitchAuthenticatedUser { Id = "1", Login = "streamer", DisplayName = "streamer", ProfileImageUrl = "" });
        var authorize = await (await PostAsync("authorize", new { account = "Streamer", otherBrowser = false })).Content.ReadFromJsonAsync<AuthorizeResponse>();
        var state = HttpUtility.ParseQueryString(new Uri(authorize!.Url).Query)["state"];

        var callback = _client.GetAsync($"/redirect?code=slow&state={state}");
        await exchanging.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await PostAsync("twitch-app", new TwitchAppRequest("other-client", "secret"));
        tokens.SetResult(new TwitchAuthTokenResponse { AccessToken = "a", RefreshToken = "r", ExpiresIn = 14000 });
        await callback;

        var result = await GetStateAsync();
        Assert.Null(result.StreamerLogin);
        Assert.NotNull(result.SignInError);
    }

    [Theory]
    [InlineData("sqlite", null, false)]
    [InlineData("postgres", null, false)]
    [InlineData("postgres", "Host=localhost;Database=bot", true)]
    public async Task DatabaseProviderVariableIsRespected(string chosen, string? connection, bool accepted)
    {
        await StartAsync(SavedConfig, databaseProvider: "PostgreSQL");

        Assert.Equal("postgres", (await GetStateAsync()).Database!.Provider);
        Assert.Equal(accepted, (await SendAsync("complete", new CompleteRequest(chosen, null, connection))).IsSuccessStatusCode);
    }

    [Fact]
    public async Task OtherComputersNeedTheCode()
    {
        await StartAsync(SavedConfig);
        _client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.5");

        var locked = await GetStateAsync();
        Assert.False(locked.Authorized);
        Assert.Equal("", locked.ClientId);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync("cancel", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync("unlock", new UnlockRequest("WRONG"))).StatusCode);

        await PostAsync("unlock", new UnlockRequest(_access.Code.ToLowerInvariant()));

        Assert.True((await GetStateAsync()).Authorized);
    }

    [Fact]
    public async Task RequestsFromOtherWebsitesAreRefused()
    {
        await StartAsync(SavedConfig);

        var response = await _client.PostAsJsonAsync("/api/setup/cancel", new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(_finished.Task.IsCompleted);
    }

    [Fact]
    public void LoginTicketsExpireAndSurviveWrongGuesses()
    {
        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(DateTimeOffset.UnixEpoch);
        var login = new SetupLogin(time);
        var user = new TwitchAuthenticatedUser { Id = "1", Login = "streamer", DisplayName = "Streamer", ProfileImageUrl = "" };

        Assert.Null(login.Redeem(""));
        var token = login.Issue(user);
        Assert.Null(login.Redeem("wrong"));
        Assert.Same(user, login.Redeem(token));

        token = login.Issue(user);
        time.GetUtcNow().Returns(DateTimeOffset.UnixEpoch + SetupLogin.Lifetime);
        Assert.Null(login.Redeem(token));
    }

    [Fact]
    public void RepeatedWrongCodesReplaceTheCode()
    {
        var access = new SetupAccess(_announcedCodes.Add);
        var original = access.Code;

        for (var i = 0; i < 5; i++) Assert.False(access.TryUnlock("WRONG"));

        Assert.False(access.TryUnlock(original));
        Assert.True(access.TryUnlock(Assert.Single(_announcedCodes)));
    }

    [Theory]
    [InlineData("not a connection string")]
    [InlineData("Host=localhost")]
    public async Task InvalidPostgresConnectionIsExplained(string connectionString) =>
        await Assert.ThrowsAsync<SetupException>(() => SetupSession.TestPostgresAsync(connectionString));

    private async Task WaitForAppTokenRequestAsync()
    {
        for (var i = 0; i < 100 && !_auth.ReceivedCalls().Any(c => c.GetMethodInfo().Name == nameof(IAuthClient.GetAppAccessTokenAsync)); i++)
            await Task.Delay(50);
    }

    private async Task StartAsync(string? config = null, string? databaseProvider = null)
    {
        if (config != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SecretsFile)!);
            await File.WriteAllTextAsync(SecretsFile, config);
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _root, WebRootPath = _root });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection([new("Secrets:SecretsConf", SecretsFile), new("DATABASE_PROVIDER", databaseProvider)]);
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.All);
        _access = new SetupAccess(_announcedCodes.Add);
        builder.Services.AddSetup(SecretsFile, _access, _login);
        builder.Services.AddSingleton(_auth);
        _app = builder.Build();
        _app.UseSetup(outcome => _finished.TrySetResult(outcome));
        await _app.StartAsync();
        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    private async Task<string> SignInAsync(SetupAccount account, string login)
    {
        var token = $"{login}-user-token";
        _auth.ExchangeCodeAsync("client", "secret", login, Arg.Any<string>())
            .Returns(new TwitchAuthTokenResponse { AccessToken = token, RefreshToken = $"{login}-refresh-token", ExpiresIn = 14000 });
        _auth.GetAuthenticatedUserAsync("client", token)
            .Returns(new TwitchAuthenticatedUser { Id = "1", Login = login, DisplayName = login, ProfileImageUrl = "" });

        var authorize = await (await PostAsync("authorize", new { account = account.ToString(), otherBrowser = false })).Content.ReadFromJsonAsync<AuthorizeResponse>();
        var state = HttpUtility.ParseQueryString(new Uri(authorize!.Url).Query)["state"];
        var callback = $"/redirect?code={login}&state={state}";
        Assert.Equal(HttpStatusCode.Redirect, (await _client.GetAsync(callback)).StatusCode);
        return callback;
    }

    private async Task<SetupState> GetStateAsync() => (await _client.GetFromJsonAsync<SetupState>("/api/setup/state"))!;

    private async Task<HttpResponseMessage> SendAsync(string path, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/setup/{path}") { Content = JsonContent.Create(body) };
        request.Headers.Add(SetupEndpoints.RequestHeader, "1");
        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object body)
    {
        var response = await SendAsync(path, body);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return response;
    }

    private JObject ReadConfig() => JObject.Parse(File.ReadAllText(SecretsFile));
}
