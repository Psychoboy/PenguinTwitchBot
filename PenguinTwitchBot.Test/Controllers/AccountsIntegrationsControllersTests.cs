using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.TwitchApi.Models.Chat;

namespace PenguinTwitchBot.Test.Controllers;

public class AccountsIntegrationsControllersTests
{
    private readonly ISettingsFileManager _files = Substitute.For<ISettingsFileManager>();

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<ObjectResult>(result.Result).Value);

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    private Dictionary<string, object?> SavedSettings()
    {
        var call = Assert.Single(_files.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ISettingsFileManager.AddOrUpdateAppSettings));
        return ((IEnumerable<KeyValuePair<string, object?>>)call.GetArguments()[0]!).ToDictionary(k => k.Key, k => k.Value);
    }

    #region Bot auth

    private readonly ITwitchService _twitch = Substitute.For<ITwitchService>();
    private readonly ITwitchChatBot _chatBot = Substitute.For<ITwitchChatBot>();
    private readonly IGettingStartedService _gettingStarted = Substitute.For<IGettingStartedService>();

    private BotAuthController BotAuth(IConfiguration? config = null) =>
        new(config ?? Config(), _files, _twitch, _chatBot, _gettingStarted, NullLogger<BotAuthController>.Instance);

    [Fact]
    public async Task BotAuth_StatusNeverReturnsSecrets()
    {
        var config = Config(
            ("broadcaster", "streamer"),
            ("botName", "helperbot"),
            ("twitchClientId", "client123"),
            ("twitchClientSecret", "super-secret"),
            ("Twitch:ExtensionSecret", "legacy-secret"));
        _twitch.IsServiceUp().Returns(true);
        _twitch.GetStatus().Returns(TwitchServiceStatus.Connected);
        _twitch.GetBroadcasterUserId().Returns("1234");
        _chatBot.IsConnected().Returns(true);

        var status = ValueOf(await BotAuth(config).GetStatus());

        Assert.Equal(new BotAuthStatusDto("streamer", "1234", true, "Connected", "helperbot", true, "client123", true, true), status);
        Received.InOrder(() =>
        {
            _twitch.GetBroadcasterUserId();
            _twitch.IsServiceUp();
            _twitch.GetStatus();
        });
    }

    [Fact]
    public async Task BotAuth_StatusReportsUnavailableWhenTwitchThrows()
    {
        _twitch.IsServiceUp().Throws(new InvalidOperationException("down"));
        _chatBot.IsConnected().ThrowsAsync(new InvalidOperationException("down"));

        var status = ValueOf(await BotAuth().GetStatus());

        Assert.False(status.StreamerConnected);
        Assert.Equal("Unavailable", status.StreamerStatus);
        Assert.False(status.BotTokenValid);
    }

    [Theory]
    [InlineData("", "bot", "client", null, null)]
    [InlineData("has space", "bot", "client", null, null)]
    [InlineData("streamer", "this_name_is_way_too_long_for_twitch", "client", null, null)]
    [InlineData("streamer", "bot", "", null, null)]
    [InlineData("streamer", "bot", "client id", null, null)]
    [InlineData("streamer", "bot", "client", "", null)]
    [InlineData("streamer", "bot", "client", null, "not base64!")]
    [InlineData("streamer", "bot", "client", null, "c2hvcnQ=")]
    public async Task BotAuth_SaveValidatesInput(string broadcaster, string bot, string clientId, string? clientSecret, string? extensionSecret)
    {
        var result = await BotAuth().SaveAppConfig(new SaveTwitchAppConfigRequest(broadcaster, bot, clientId, clientSecret, extensionSecret));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await _files.DidNotReceiveWithAnyArgs().AddOrUpdateAppSettings(default!);
    }

    [Fact]
    public async Task BotAuth_SaveKeepsSecretsThatWereNotSent()
    {
        await BotAuth().SaveAppConfig(new SaveTwitchAppConfigRequest(" streamer ", "helper_bot", "client123", null, null));

        Assert.Equal(
            new Dictionary<string, object?> { ["broadcaster"] = "streamer", ["botName"] = "helper_bot", ["twitchClientId"] = "client123" },
            SavedSettings());
    }

    [Fact]
    public async Task BotAuth_SaveReplacesClientSecretAndClearsExtensionSecret()
    {
        await BotAuth().SaveAppConfig(new SaveTwitchAppConfigRequest("streamer", "bot", "client", "new-secret", ""));

        var saved = SavedSettings();
        Assert.Equal("new-secret", saved["twitchClientSecret"]);
        Assert.Equal("", saved["TwitchExtension:Secret"]);
    }

    [Fact]
    public async Task BotAuth_SaveAcceptsValidExtensionSecret()
    {
        var secret = Convert.ToBase64String(new byte[32]);

        Assert.Equal(StatusCodes.Status200OK, StatusOf(await BotAuth().SaveAppConfig(new SaveTwitchAppConfigRequest("streamer", "bot", "client", null, secret))));
        Assert.Equal(secret, SavedSettings()["TwitchExtension:Secret"]);
    }

    [Fact]
    public async Task BotAuth_PingRequiresConnectedBotAndReportsDrops()
    {
        var controller = BotAuth(Config(("ApplicationTitle", "Waffle Bot")));
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.SendTestPing()));

        _chatBot.IsConnected().Returns(true);
        _chatBot.SendMessage(Arg.Any<string>(), Arg.Any<bool>()).Returns(
            new SendChatMessageResult("1", false, new SendChatMessageDropReason("msg_duplicate", "Duplicate message.")),
            new SendChatMessageResult("2", true, null));

        var dropped = ValueOf(await controller.SendTestPing());
        Assert.False(dropped.Success);
        Assert.Contains("Duplicate message.", dropped.Message);
        await _gettingStarted.DidNotReceive().RecordBotTestAsync();

        Assert.True(ValueOf(await controller.SendTestPing()).Success);
        await _gettingStarted.Received(1).RecordBotTestAsync();

        _gettingStarted.RecordBotTestAsync().Returns(Task.FromException(new InvalidOperationException("Database is locked.")));
        Assert.True(ValueOf(await controller.SendTestPing()).Success);
        await _chatBot.Received().SendMessage(Arg.Is<string>(m => m.Contains("Waffle Bot")), Arg.Any<bool>());
    }

    [Fact]
    public async Task BotAuth_ValidateAndRefreshReportOutcome()
    {
        _twitch.ValidateAndRefreshToken().Returns(false);
        _chatBot.RefreshAccessToken().ThrowsAsync(new HttpRequestException("network"));
        var controller = BotAuth();

        Assert.False(ValueOf(await controller.ValidateStreamerToken()).Success);
        Assert.False(ValueOf(await controller.RefreshBotToken()).Success);
    }

    #endregion

    #region Integrations

    private readonly IDiscordService _discord = Substitute.For<IDiscordService>();
    private readonly IDiscordLookupService _lookup = Substitute.For<IDiscordLookupService>();
    private readonly IIntegrationTestService _tester = Substitute.For<IIntegrationTestService>();
    private readonly IFeatureRuntimeCoordinator _features = Substitute.For<IFeatureRuntimeCoordinator>();

    private IntegrationsController Integrations(IConfiguration? config = null) =>
        new(config ?? Config(), _files, _discord, _lookup, _tester, _features, NullLogger<IntegrationsController>.Instance);

    [Fact]
    public void Integrations_GetReportsKeyPresenceOnlyAndKeepsIdsAsStrings()
    {
        var config = Config(
            ("youtubeApi", "yt-key"),
            ("Discord:discordToken", "discord-token"),
            ("Discord:DiscordServerId", "1234567890123456789"),
            ("Discord:BroadcastChannel", "not-a-number"),
            ("OpenAI:ApiKey", ""));
        _discord.ServiceStatus().Returns(Discord.ConnectionState.Connected);

        var settings = ValueOf(Integrations(config).Get());

        Assert.True(settings.Youtube.HasApiKey);
        Assert.False(settings.Youtube.SongLookupApiFallback);
        Assert.True(settings.Discord.HasToken);
        Assert.True(settings.Discord.Connected);
        Assert.Equal("1234567890123456789", settings.Discord.ServerId);
        Assert.Equal("0", settings.Discord.BroadcastChannelId);
        Assert.False(settings.Weather.HasApiKey);
        Assert.False(settings.OpenAi.HasApiKey);
    }

    [Theory]
    [InlineData("https://example.com/search", false)]
    [InlineData("ftp://example.com/{0}", false)]
    [InlineData("example.com/{0}", false)]
    [InlineData("https://example.com/search?q={0}", true)]
    public void Integrations_LookupUrlValidation(string url, bool valid)
    {
        Assert.Equal(valid, IntegrationsController.IsValidLookupUrl(url));
    }

    [Fact]
    public async Task Integrations_SaveYoutubeRejectsBadUrlAndKeepsKeyWhenNull()
    {
        var controller = Integrations();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveYoutube(new SaveYoutubeIntegrationRequest(null, "https://x.test/", "", true))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveYoutube(new SaveYoutubeIntegrationRequest(null, "", "", null))));

        await controller.SaveYoutube(new SaveYoutubeIntegrationRequest(null, " https://x.test/?q={0} ", " items[0].id ", true));
        var saved = SavedSettings();
        Assert.False(saved.ContainsKey("youtubeApi"));
        Assert.Equal("https://x.test/?q={0}", saved["YouTube:SongLookupUrl"]);
        Assert.Equal("items[0].id", saved["YouTube:SongLookupJsonPath"]);
        Assert.Equal(true, saved["YouTube:SongLookupApiFallback"]);
    }

    [Fact]
    public async Task Integrations_SaveDiscordValidatesIdsAndRestartsWhenTokenChanges()
    {
        _features.IsEnabled(FeatureKeys.DiscordService).Returns(true);
        var controller = Integrations(Config(("Discord:discordToken", "old")));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveDiscord(new SaveDiscordIntegrationRequest(null, "abc", "0", "0", "0", false))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveDiscord(new SaveDiscordIntegrationRequest(null, "-1", "0", "0", "0", false))));
        await _files.DidNotReceiveWithAnyArgs().AddOrUpdateAppSettings(default!);

        var result = ValueOf(await controller.SaveDiscord(new SaveDiscordIntegrationRequest("new", "1234567890123456789", "", "5", "0", false)));

        Assert.True(result.Restarted);
        await _discord.Received(1).RestartAsync(Arg.Any<CancellationToken>());
        var saved = SavedSettings();
        Assert.Equal("new", saved["Discord:discordToken"]);
        Assert.Equal(1234567890123456789UL, saved["Discord:DiscordServerId"]);
        Assert.Equal(0UL, saved["Discord:BroadcastChannel"]);
        Assert.Equal(5UL, saved["Discord:PingRoleWhenLive"]);
    }

    [Fact]
    public async Task Integrations_SaveDiscordWithoutTokenChangeDoesNotRestart()
    {
        _features.IsEnabled(FeatureKeys.DiscordService).Returns(true);

        var result = ValueOf(await Integrations(Config(("Discord:discordToken", "same"))).SaveDiscord(new SaveDiscordIntegrationRequest(null, "1", "2", "3", "4", false)));

        Assert.False(result.Restarted);
        await _discord.DidNotReceiveWithAnyArgs().RestartAsync(default);
        Assert.False(SavedSettings().ContainsKey("Discord:discordToken"));
    }

    [Fact]
    public async Task Integrations_SaveSecretsCanBeCleared()
    {
        var controller = Integrations();

        await controller.SaveOpenAi(new SaveOpenAiIntegrationRequest(""));

        Assert.Equal("", SavedSettings()["OpenAI:ApiKey"]);
    }

    [Fact]
    public async Task Integrations_TestUsesStoredKeyWhenNoneIsSent()
    {
        _tester.TestWeatherAsync("stored-key", "Paris").Returns(new IntegrationTestResult { Success = true, StatusCode = 200, Summary = "OK" });
        var controller = Integrations(Config(("Weather:ApiKey", "stored-key"), ("Weather:DefaultLocation", "Paris")));

        var result = ValueOf(await controller.Test("weather", new IntegrationTestRequest(null, null)));

        Assert.True(result.Success);
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.Test("openai", new IntegrationTestRequest(null, null))));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.Test("unknown", null)));
    }

    [Fact]
    public async Task Integrations_TestPrefersTheSentKey()
    {
        _tester.TestOpenAiAsync("typed").Returns(new IntegrationTestResult { Success = false, StatusCode = 401, Summary = "Unauthorized" });

        var result = ValueOf(await Integrations(Config(("OpenAI:ApiKey", "stored"))).Test("openai", new IntegrationTestRequest(" typed ", null)));

        Assert.Equal((false, 401), (result.Success, result.StatusCode));
        await _tester.DidNotReceive().TestOpenAiAsync("stored");
    }

    [Fact]
    public async Task Integrations_LookupUsesCacheWhenConnectedWithStoredToken()
    {
        _discord.ServiceStatus().Returns(Discord.ConnectionState.Connected);
        _discord.GetCachedGuilds().Returns([new DiscordGuildInfo(1234567890123456789, "Guild")]);
        _discord.GetCachedTextChannels(1234567890123456789).Returns([new DiscordChannelInfo(2, "general")]);
        _discord.GetCachedRoles(1234567890123456789).Returns([new DiscordRoleInfo(3, "Live")]);

        var result = ValueOf(await Integrations(Config(("Discord:discordToken", "stored"))).LookupDiscord(new DiscordLookupRequest(null, "1234567890123456789")));

        Assert.Equal("1234567890123456789", Assert.Single(result.Guilds).Id);
        Assert.Equal("general", Assert.Single(result.Channels).Name);
        Assert.Equal("Live", Assert.Single(result.Roles).Name);
        await _lookup.DidNotReceiveWithAnyArgs().GetGuildsAsync(default!);
    }

    [Fact]
    public async Task Integrations_LookupWithTypedTokenUsesApiAndReportsFailures()
    {
        _lookup.GetGuildsAsync("typed").Returns([("10", "Guild")]);
        _lookup.GetTextChannelsAsync("typed", "10").Returns([("11", "general")]);
        _lookup.GetRolesAsync("typed", "10").Returns([("12", "Live")]);
        _lookup.GetGuildsAsync("bad").ThrowsAsync(new HttpRequestException("401 Unauthorized"));
        var controller = Integrations();

        var result = ValueOf(await controller.LookupDiscord(new DiscordLookupRequest("typed", "10")));
        Assert.Equal(("11", "12"), (Assert.Single(result.Channels).Id, Assert.Single(result.Roles).Id));

        var padded = ValueOf(await controller.LookupDiscord(new DiscordLookupRequest("typed", "010")));
        Assert.Equal(("11", "12"), (Assert.Single(padded.Channels).Id, Assert.Single(padded.Roles).Id));

        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(await controller.LookupDiscord(new DiscordLookupRequest("bad", null))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.LookupDiscord(new DiscordLookupRequest(null, null))));
    }

    #endregion
}
