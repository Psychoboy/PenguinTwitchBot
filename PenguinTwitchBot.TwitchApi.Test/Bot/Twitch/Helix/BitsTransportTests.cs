using System.Net;
using NSubstitute;
using PenguinTwitchBot.TwitchApi.Helix;
using PenguinTwitchBot.TwitchApi.Models.Bits;

namespace PenguinTwitchBot.Test.Bot.Twitch.Helix;

public class BitsTransportTests
{
    [Fact]
    public async Task GetCustomPowerUps_ReadsThePowerUpsForTheBroadcaster()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"data":[{"id":"p1","title":"Confetti","bits":300,"is_enabled":false,"image":null}]}""");

        var powerUps = await Transport(handler).GetCustomPowerUpsAsync("cid", "token", "42");

        Assert.Equal([new CustomPowerUpReward("p1", "Confetti", 300)], powerUps);
        Assert.Equal("https://api.twitch.tv/helix/bits/custom_power_ups?broadcaster_id=42", handler.RequestUri?.ToString());
    }

    [Fact]
    public async Task GetCustomPowerUps_IsEmptyWhenTheChannelHasNoAccess() =>
        Assert.Empty(await Transport(new StubHandler(HttpStatusCode.Forbidden, "{}")).GetCustomPowerUpsAsync("cid", "token", "42"));

    [Fact]
    public async Task GetCustomPowerUps_ThrowsOnOtherFailures() =>
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Transport(new StubHandler(HttpStatusCode.Unauthorized, "{}")).GetCustomPowerUpsAsync("cid", "token", "42"));

    private static BitsTransport Transport(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(new HttpClient(handler));
        return new BitsTransport(factory);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
