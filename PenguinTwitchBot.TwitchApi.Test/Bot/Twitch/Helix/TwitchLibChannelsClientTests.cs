using Microsoft.Extensions.Logging;
using PenguinTwitchBot.TwitchApi.Helix;
using PenguinTwitchBot.TwitchApi.Models.Channels;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Twitch.Helix;

public class ChannelsClientTests
{
    [Fact]
    public async Task GetChannelInformationAsync_SuccessfulCall_ReturnsResponse()
    {
        // Arrange
        var logger = Substitute.For<ILogger<ChannelsClient>>();
        var transport = Substitute.For<IChannelsTransport>();
        
        var expectedResponse = new GetChannelInformationResponse([]);
        transport.GetChannelInformationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult(expectedResponse));

        var client = new ChannelsClient(logger, transport);

        // Act
        var result = await client.GetChannelInformationAsync("client", "token", "broadcaster123");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expectedResponse, result);
    }

    [Fact]
    public async Task GetChannelInformationAsync_TransientError_RetriesAndSucceeds()
    {
        // Arrange
        var logger = Substitute.For<ILogger<ChannelsClient>>();
        var transport = Substitute.For<IChannelsTransport>();
        
        var expectedResponse = new GetChannelInformationResponse([]);
        
        transport.GetChannelInformationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(
                Task.FromException<GetChannelInformationResponse>(new HttpRequestException("Transient")),
                Task.FromResult(expectedResponse)
            );

        var client = new ChannelsClient(logger, transport);

        // Act
        var result = await client.GetChannelInformationAsync("client", "token", "broadcaster123");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expectedResponse, result);
        await transport.Received(2).GetChannelInformationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task GetChannelFollowersAsync_SuccessfulCall_ReturnsResponse()
    {
        // Arrange
        var logger = Substitute.For<ILogger<ChannelsClient>>();
        var transport = Substitute.For<IChannelsTransport>();
        
        var expectedResponse = new GetChannelFollowersResponse([]);
        transport.GetChannelFollowersAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>())
            .Returns(Task.FromResult(expectedResponse));

        var client = new ChannelsClient(logger, transport);

        // Act
        var result = await client.GetChannelFollowersAsync("client", "token", "broadcaster123", "user456", 1, null);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expectedResponse, result);
    }

    [Fact]
    public async Task GetChannelFollowersAsync_WithNullUserIdAndCursor_ReturnsPaginatedResponse()
    {
        // Arrange
        var logger = Substitute.For<ILogger<ChannelsClient>>();
        var transport = Substitute.For<IChannelsTransport>();

        var follower = new ChannelFollower("user1", "user1login", "User1", "2026-01-01T00:00:00Z");
        var expectedResponse = new GetChannelFollowersResponse([follower], Cursor: "cursor-next", Total: 42);
        transport.GetChannelFollowersAsync("client", "token", "broadcaster123", null, 100, "cursor-prev")
            .Returns(Task.FromResult(expectedResponse));

        var client = new ChannelsClient(logger, transport);

        // Act
        var result = await client.GetChannelFollowersAsync("client", "token", "broadcaster123", null, 100, "cursor-prev");

        // Assert
        Assert.Single(result.Data);
        Assert.Equal("cursor-next", result.Cursor);
        Assert.Equal(42, result.Total);
    }

    [Fact]
    public async Task GetChannelEditorsAsync_NonTransientError_ThrowsImmediately()
    {
        // Arrange
        var logger = Substitute.For<ILogger<ChannelsClient>>();
        var transport = Substitute.For<IChannelsTransport>();
        
        var exception = new InvalidOperationException("Non-transient error");
        transport.GetChannelEditorsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromException<GetChannelEditorsResponse>(exception));

        var client = new ChannelsClient(logger, transport);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => 
            client.GetChannelEditorsAsync("client", "token", "broadcaster123"));
    }

    [Fact]
    public async Task ChannelsTransport_GetChannelVipsAsync_RequestsAPageAndReturnsCursor()
    {
        var handler = new CapturingHandler("""{"data":[{"user_id":"u1","user_name":"Alice","user_login":"alice"}],"pagination":{"cursor":"next"}}""");
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.twitch.tv/helix/")
        });

        var result = await new ChannelsTransport(factory).GetChannelVipsAsync("client", "token", "b1", "abc");

        Assert.Equal("/helix/channels/vips", handler.LastRequestUri!.AbsolutePath);
        var query = handler.LastRequestUri.Query;
        Assert.Contains("broadcaster_id=b1", query);
        Assert.Contains("first=100", query);
        Assert.Contains("after=abc", query);
        Assert.Equal("next", result.Cursor);
        var vip = Assert.Single(result.Data);
        Assert.Equal(("u1", "alice", "Alice"), (vip.UserId, vip.UserLogin, vip.UserName));
    }

    [Fact]
    public async Task ChannelsTransport_RemoveChannelVipAsync_SendsADeleteForTheUser()
    {
        var handler = new CapturingHandler("");
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.twitch.tv/helix/")
        });

        await new ChannelsTransport(factory).RemoveChannelVipAsync("client", "token", "b1", "u1");

        Assert.Equal(HttpMethod.Delete, handler.LastMethod);
        Assert.Equal("/helix/channels/vips", handler.LastRequestUri!.AbsolutePath);
        Assert.Contains("broadcaster_id=b1", handler.LastRequestUri.Query);
        Assert.Contains("user_id=u1", handler.LastRequestUri.Query);
    }

    [Fact]
    public async Task ChannelsTransport_RemoveChannelVipAsync_TreatsNotAVipAsDone()
    {
        var handler = new CapturingHandler("", System.Net.HttpStatusCode.UnprocessableEntity);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.twitch.tv/helix/")
        });

        await new ChannelsTransport(factory).RemoveChannelVipAsync("client", "token", "b1", "u1");

        Assert.Equal(HttpMethod.Delete, handler.LastMethod);
    }

    private sealed class CapturingHandler(string json, System.Net.HttpStatusCode status = System.Net.HttpStatusCode.OK) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }
        public HttpMethod? LastMethod { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            LastMethod = request.Method;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
