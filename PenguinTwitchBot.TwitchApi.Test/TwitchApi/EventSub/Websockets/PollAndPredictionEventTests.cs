using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.TwitchApi.EventSub;
using PenguinTwitchBot.TwitchApi.EventSub.EventArgs;
using PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel;
using PenguinTwitchBot.TwitchApi.EventSub.Websockets;
using PenguinTwitchBot.TwitchApi.EventSub.Websockets.Client;

namespace PenguinTwitchBot.Test.TwitchApi.EventSub.Websockets;

public class PollAndPredictionEventTests
{
    private readonly IWebsocketClient _websocket = Substitute.For<IWebsocketClient>();
    private readonly EventSubWebsocketClient _client;
    private readonly List<string> _received = [];
    private ChannelPoll? _poll;
    private ChannelPrediction? _prediction;

    public PollAndPredictionEventTests()
    {
        _client = new EventSubWebsocketClient(NullLogger<EventSubWebsocketClient>.Instance, Substitute.For<IServiceProvider>(), _websocket);
        _client.ChannelPollBegin += (_, e) => Poll("channel.poll.begin", e.Event);
        _client.ChannelPollProgress += (_, e) => Poll("channel.poll.progress", e.Event);
        _client.ChannelPollEnd += (_, e) => Poll("channel.poll.end", e.Event);
        _client.ChannelPredictionBegin += (_, e) => Prediction("channel.prediction.begin", e.Event);
        _client.ChannelPredictionProgress += (_, e) => Prediction("channel.prediction.progress", e.Event);
        _client.ChannelPredictionLock += (_, e) => Prediction("channel.prediction.lock", e.Event);
        _client.ChannelPredictionEnd += (_, e) => Prediction("channel.prediction.end", e.Event);
    }

    private Task Poll(string name, ChannelPoll poll)
    {
        _received.Add(name);
        _poll = poll;
        return Task.CompletedTask;
    }

    private Task Prediction(string name, ChannelPrediction prediction)
    {
        _received.Add(name);
        _prediction = prediction;
        return Task.CompletedTask;
    }

    private void Send(string type, string body)
    {
        var message = $$$"""
            {"metadata":{"message_id":"m1","message_type":"notification","message_timestamp":"2027-01-02T12:00:00Z","subscription_type":"{{{type}}}","subscription_version":"1"},
            "payload":{"subscription":{},"event":{{{body}}}}}
            """;
        _websocket.OnDataReceived += Raise.Event<AsyncEventHandler<DataReceivedEventArgs>>(_websocket, new DataReceivedEventArgs { Bytes = Encoding.UTF8.GetBytes(message) });
    }

    [Theory]
    [InlineData("channel.poll.begin", "", "")]
    [InlineData("channel.poll.progress", "", ",\"bits_votes\":0,\"channel_points_votes\":7,\"votes\":12")]
    [InlineData("channel.poll.end", ",\"status\":\"completed\",\"ended_at\":\"2027-01-02T12:05:00.1234567Z\"", ",\"bits_votes\":0,\"channel_points_votes\":7,\"votes\":12")]
    public void PollEvents_AreRead(string type, string ending, string votes)
    {
        Send(type, $$"""
            {"id":"1243456","broadcaster_user_id":"1337","title":"Aren't shoes just really hard socks?","choices":[{"id":"123","title":"Yeah!"{{votes}}}],
            "bits_voting":{"is_enabled":false,"amount_per_vote":0},"channel_points_voting":{"is_enabled":true,"amount_per_vote":10},
            "started_at":"2027-01-02T12:00:00.1234567Z","ends_at":"2027-01-02T12:05:00.1234567Z"{{ending}}}
            """);

        Assert.Equal([type], _received);
        Assert.Equal(("1243456", votes == "" ? null : 12L), (_poll!.Id, _poll.Choices[0].Votes));
        Assert.Equal(ending == "" ? null : "completed", _poll.Status);
        Assert.Equal(TimeSpan.FromMinutes(5), _poll.EndsAt - _poll.StartedAt);
    }

    [Theory]
    [InlineData("channel.prediction.begin", ",\"locks_at\":\"2027-01-02T12:02:00Z\"", "")]
    [InlineData("channel.prediction.progress", ",\"locks_at\":\"2027-01-02T12:02:00Z\"", ",\"users\":10,\"channel_points\":15000,\"top_predictors\":[{\"user_id\":\"1\",\"channel_points_won\":null,\"channel_points_used\":500}]")]
    [InlineData("channel.prediction.lock", ",\"locked_at\":\"2027-01-02T12:02:00Z\"", ",\"users\":10,\"channel_points\":15000,\"top_predictors\":[]")]
    [InlineData("channel.prediction.end", ",\"status\":\"resolved\",\"winning_outcome_id\":\"12\",\"ended_at\":\"2027-01-02T12:03:00Z\"", ",\"users\":10,\"channel_points\":15000")]
    public void PredictionEvents_AreRead(string type, string extra, string totals)
    {
        Send(type, $$"""
            {"id":"77","title":"Win?","outcomes":[{"id":"12","title":"Yeah!","color":"blue"{{totals}}}],"started_at":"2027-01-02T12:00:00Z"{{extra}}}
            """);

        Assert.Equal([type], _received);
        Assert.Equal(("77", "blue", totals == "" ? null : 15000L), (_prediction!.Id, _prediction.Outcomes[0].Color, _prediction.Outcomes[0].ChannelPoints));
        Assert.Equal(type.EndsWith("end") ? "12" : null, _prediction.WinningOutcomeId);
        Assert.Equal(type.EndsWith("lock"), _prediction.LockedAt != null);
    }
}
