using System.Net;
using NSubstitute;
using PenguinTwitchBot.TwitchApi.Helix;

namespace PenguinTwitchBot.Test.Bot.Twitch.Helix;

public class PollsAndPredictionsTransportTests
{
    [Fact]
    public async Task GetLatestPoll_ReadsTheNewestPoll()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"data":[{"id":"p1","title":"Heads or Tails?","choices":[{"id":"a","title":"Heads","votes":3,"channel_points_votes":0},{"id":"b","title":"Tails","votes":1}],
            "status":"ACTIVE","duration":1800,"started_at":"2027-01-02T12:00:00Z"}],"pagination":{}}
            """);

        var poll = await new PollsTransport(Factory(handler)).GetLatestPollAsync("cid", "token", "42");

        Assert.Equal("https://api.twitch.tv/helix/polls?broadcaster_id=42&first=1", handler.RequestUri?.ToString());
        Assert.Equal(("p1", "ACTIVE", 1800, null), (poll!.Id, poll.Status, poll.DurationSeconds, poll.EndedAt));
        Assert.Equal([3, 1], poll.Choices.Select(c => c.Votes));
    }

    [Fact]
    public async Task GetLatestPrediction_ReadsTheNewestPrediction()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"data":[{"id":"x1","title":"Win?","winning_outcome_id":null,"outcomes":[{"id":"y","title":"Yes","users":2,"channel_points":500,"top_predictors":null,"color":"BLUE"},
            {"id":"n","title":"No","users":0,"channel_points":0,"top_predictors":null,"color":"PINK"}],"prediction_window":120,"status":"LOCKED",
            "created_at":"2027-01-02T12:00:00Z","ended_at":null,"locked_at":"2027-01-02T12:02:00Z"}]}
            """);

        var prediction = await new PredictionsTransport(Factory(handler)).GetLatestPredictionAsync("cid", "token", "42");

        Assert.Equal("https://api.twitch.tv/helix/predictions?broadcaster_id=42&first=1", handler.RequestUri?.ToString());
        Assert.Equal(("LOCKED", 120, null), (prediction!.Status, prediction.WindowSeconds, prediction.EndedAt));
        Assert.Equal((2, 500), (prediction.Outcomes[0].Users, prediction.Outcomes[0].ChannelPoints));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"data":[]}""")]
    [InlineData(HttpStatusCode.Forbidden, "{}")]
    public async Task NothingIsReturnedWithoutAnyOrWithoutAccess(HttpStatusCode status, string body)
    {
        Assert.Null(await new PollsTransport(Factory(new StubHandler(status, body))).GetLatestPollAsync("cid", "token", "42"));
        Assert.Null(await new PredictionsTransport(Factory(new StubHandler(status, body))).GetLatestPredictionAsync("cid", "token", "42"));
    }

    private static IHttpClientFactory Factory(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(new HttpClient(handler));
        return factory;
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
