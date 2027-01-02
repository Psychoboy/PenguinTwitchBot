using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.Auth;
using PenguinTwitchBot.TwitchApi.Helix;
using PenguinTwitchBot.TwitchApi.Models.Auth;
using PenguinTwitchBot.TwitchApi.Models.EventSub;
using PenguinTwitchBot.TwitchApi.Models.Users;

namespace PenguinTwitchBot.Test.Bot.TwitchServices;

public class TwitchServiceSubscriptionTests
{
    private readonly ILogger<TwitchService> _logger = Substitute.For<ILogger<TwitchService>>();
    private readonly IConfiguration _config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["twitchAccessToken"] = "access-token",
        ["twitchRefreshToken"] = "refresh-token",
        ["twitchClientId"] = "client-id",
        ["twitchClientSecret"] = "client-secret",
        ["broadcaster"] = "broadcaster"
    }).Build();
    private readonly IUsersClient _usersClient = Substitute.For<IUsersClient>();
    private readonly IAuthClient _authClient = Substitute.For<IAuthClient>();
    private readonly IModerationClient _moderationClient = Substitute.For<IModerationClient>();

    private TwitchService CreateSut()
    {
        var settingsManager = new SettingsFileManager(Substitute.For<ILogger<SettingsFileManager>>(), _config);
        return new TwitchService(
            _logger,
            _config,
            _authClient,
            Substitute.For<IChatClient>(),
            Substitute.For<IChannelPointsClient>(),
            Substitute.For<IBitsClient>(),
            _moderationClient,
            Substitute.For<IChannelsClient>(),
            Substitute.For<IStreamsClient>(),
            Substitute.For<IClipsClient>(),
            Substitute.For<IGamesClient>(),
            Substitute.For<ISubscriptionsClient>(),
            Substitute.For<IRaidsClient>(),
            _usersClient,
            Substitute.For<IScheduleClient>(),
            Substitute.For<ITeamsClient>(),
            Substitute.For<IPollsClient>(),
            Substitute.For<IPredictionsClient>(),
            settingsManager,
            Substitute.For<IPenguinDispatcher>(),
            Substitute.For<IChatMessageIdTracker>());
    }

    [Theory]
    [InlineData("channel.custom_power_up_redemption.add")]
    [InlineData("channel.poll.begin")]
    [InlineData("channel.prediction.end")]
    public async Task RejectedOptionalSubscription_DoesNotStopTheOtherSubscriptions(string rejected)
    {
        _authClient.ValidateAccessTokenAsync(Arg.Any<string>()).Returns(new TokenValidation(3600));
        _usersClient.GetUsersAsync("client-id", "access-token", Arg.Any<List<string>?>(), Arg.Any<List<string>?>())
            .Returns(new GetUsersResponse([new User("b1", "broadcaster", "Broadcaster", "", default)]));
        var requested = new List<string>();
        _moderationClient.CreateEventSubSubscriptionAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Do<string>(requested.Add), Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(), Arg.Any<EventSubTransportMethod>(), Arg.Any<string>())
            .Returns(call => call.ArgAt<string>(2) == rejected
                ? throw new HttpRequestException("rejected")
                : new EventSubSubscriptionResult(true));

        Assert.True(await CreateSut().SubscribeToAllTheStuffs("session"));

        Assert.Contains(rejected, requested);
        Assert.Contains("channel.poll.progress", requested);
        Assert.Contains("channel.prediction.lock", requested);
        Assert.Contains("channel.channel_points_custom_reward_redemption.add", requested);
        Assert.Contains("channel.chat.notification", requested);
    }
}
