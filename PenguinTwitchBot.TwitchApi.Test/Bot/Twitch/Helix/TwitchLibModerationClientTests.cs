using PenguinTwitchBot.TwitchApi.Helix;
using PenguinTwitchBot.TwitchApi.Models.EventSub;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace PenguinTwitchBot.Test.Bot.Twitch.Helix;

public class ModerationClientTests
{
    [Fact]
    public async Task CreateEventSubSubscriptionAsync_ShouldReturnEnabled_WhenTransportSucceeds()
    {
        var logger = Substitute.For<ILogger<ModerationClient>>();
        var transport = Substitute.For<IModerationTransport>();
        var response = CreateEventSubResponse();

        transport.CreateEventSubSubscriptionAsync(
            "cid",
            "token",
            "channel.chat.message",
            "1",
            Arg.Any<Dictionary<string, string>>(),
            EventSubTransportMethod.Websocket,
            "session")
            .Returns(response);

        var sut = new ModerationClient(logger, transport);

        var result = await sut.CreateEventSubSubscriptionAsync(
            "cid",
            "token",
            "channel.chat.message",
            "1",
            new Dictionary<string, string> { { "broadcaster_user_id", "1" } },
            EventSubTransportMethod.Websocket,
            "session");

        Assert.True(result.IsEnabled);
    }

    [Fact]
    public async Task CreateEventSubSubscriptionAsync_ShouldRetryTransientFailures_AndSucceed()
    {
        var logger = Substitute.For<ILogger<ModerationClient>>();
        var transport = Substitute.For<IModerationTransport>();
        var attempts = 0;

        transport.CreateEventSubSubscriptionAsync(
            "cid",
            "token",
            "channel.chat.message",
            "1",
            Arg.Any<Dictionary<string, string>>(),
            EventSubTransportMethod.Websocket,
            "session")
            .Returns(_ =>
            {
                attempts++;
                if (attempts < 2)
                {
                    throw new TimeoutException("network timeout");
                }

                return CreateEventSubResponse();
            });

        var sut = new ModerationClient(logger, transport);

        var result = await sut.CreateEventSubSubscriptionAsync(
            "cid",
            "token",
            "channel.chat.message",
            "1",
            new Dictionary<string, string> { { "broadcaster_user_id", "1" } },
            EventSubTransportMethod.Websocket,
            "session");

        Assert.NotNull(result);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task DeleteChatMessagesAsync_ShouldThrowImmediately_OnNonTransientFailure()
    {
        var logger = Substitute.For<ILogger<ModerationClient>>();
        var transport = Substitute.For<IModerationTransport>();
        var attempts = 0;

        transport.DeleteChatMessagesAsync("cid", "token", "broadcaster", "moderator", "msg-id")
            .Returns(_ =>
            {
                attempts++;
                return Task.FromException(new InvalidOperationException("bad state"));
            });

        var sut = new ModerationClient(logger, transport);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.DeleteChatMessagesAsync("cid", "token", "broadcaster", "moderator", "msg-id"));
        Assert.Equal(1, attempts);
    }

    private static EventSubSubscriptionResult CreateEventSubResponse()
    {
        return new EventSubSubscriptionResult(true);
    }

    [Fact]
    public async Task ModerationTransport_GetModeratorsAsync_WithoutUserIds_RequestsPageAndReturnsCursor()
    {
        var handler = new CapturingHandler("""{"data":[{"user_id":"u1","user_login":"alice","user_name":"Alice"}],"pagination":{"cursor":"next"}}""");
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.twitch.tv/helix/")
        });

        var result = await new ModerationTransport(factory).GetModeratorsAsync("client", "token", "b1", [], "abc");

        var query = handler.LastRequestUri!.Query;
        Assert.Contains("first=100", query);
        Assert.Contains("after=abc", query);
        Assert.Equal("next", result.Cursor);
        Assert.Equal("u1", Assert.Single(result.Data).UserId);
    }

    [Fact]
    public async Task ModerationTransport_GetModeratorsAsync_WithUserIds_DoesNotPage()
    {
        var handler = new CapturingHandler("""{"data":[]}""");
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.twitch.tv/helix/")
        });

        await new ModerationTransport(factory).GetModeratorsAsync("client", "token", "b1", ["u1"]);

        var query = handler.LastRequestUri!.Query;
        Assert.Contains("user_id=u1", query);
        Assert.DoesNotContain("first=", query);
    }

    private sealed class CapturingHandler(string json) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
