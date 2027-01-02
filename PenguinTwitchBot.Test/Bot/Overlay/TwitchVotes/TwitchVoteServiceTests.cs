using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Overlay.TwitchVotes;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel;
using PenguinTwitchBot.TwitchApi.Models.Polls;
using PenguinTwitchBot.TwitchApi.Models.Predictions;

namespace PenguinTwitchBot.Test.Bot.Overlay.TwitchVotes;

public sealed class TwitchVoteServiceTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start);
    private readonly ITwitchService _twitch = Substitute.For<ITwitchService>();
    private readonly ITwitchEventActionHandler _actions = Substitute.For<ITwitchEventActionHandler>();
    private readonly IWebSocketMessenger _messenger = Substitute.For<IWebSocketMessenger>();
    private readonly List<(string Name, ConcurrentDictionary<string, string> Variables)> _fired = [];
    private readonly TwitchVoteService _sut;

    public TwitchVoteServiceTests()
    {
        _actions.GetEndingSoonSecondsAsync(Arg.Any<string>()).Returns([30]);
        _actions.HandleVoteEventAsync(Arg.Any<string>(), Arg.Any<ConcurrentDictionary<string, string>>())
            .Returns(Task.CompletedTask)
            .AndDoes(call => _fired.Add((call.ArgAt<string>(0), call.ArgAt<ConcurrentDictionary<string, string>>(1))));
        _messenger.TryAddToQueue(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _sut = new TwitchVoteService(_twitch, _actions, _messenger, _clock, NullLogger<TwitchVoteService>.Instance);
    }

    public void Dispose() => _sut.Dispose();

    private IEnumerable<string> Names => _fired.Select(f => f.Name);
    private TwitchVoteSnapshotVote? Poll => _sut.GetSnapshot(TwitchVoteKind.Poll).Vote;
    private TwitchVoteSnapshotVote? Prediction => _sut.GetSnapshot(TwitchVoteKind.Prediction).Vote;

    private static ChannelPoll PollEvent(long? a = null, long? b = null, string? status = null, string id = "p1", int startedAfter = 0, int seconds = 60) => new()
    {
        Id = id,
        Title = "Next game?",
        Choices = [new() { Id = "a", Title = "Golf", Votes = a }, new() { Id = "b", Title = "Racing", Votes = b }],
        StartedAt = Start.AddSeconds(startedAfter),
        EndsAt = Start.AddSeconds(startedAfter + seconds),
        EndedAt = status == null ? null : Start.AddSeconds(startedAfter + seconds),
        Status = status
    };

    private static ChannelPrediction PredictionEvent(long yes = 0, long no = 0, string? status = null, string? winner = null, bool withClose = true) => new()
    {
        Id = "x1",
        Title = "Win?",
        Outcomes = [new() { Id = "y", Title = "Yes", Color = "blue", Users = 2, ChannelPoints = yes }, new() { Id = "n", Title = "No", Color = "pink", Users = 1, ChannelPoints = no }],
        StartedAt = Start,
        LocksAt = withClose ? Start.AddSeconds(120) : null,
        Status = status,
        WinningOutcomeId = winner
    };

    private async Task WaitFor(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }

    [Fact]
    public async Task Poll_RunsFromStartToEnd_AndIgnoresTheArchivedRepeat()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        Assert.Equal("active", Poll!.State);
        await _sut.OnPollAsync(PollEvent(3, 1));
        await _sut.OnPollAsync(PollEvent(3, 1, "completed"));
        await _sut.OnPollAsync(PollEvent(3, 1, "archived"));
        await _sut.OnPollAsync(PollEvent(9, 9));

        Assert.Equal([TwitchVoteEvents.PollBegin, TwitchVoteEvents.PollEnd], Names);
        var end = _fired[^1].Variables;
        Assert.Equal(("Golf", "75", "4", "completed", "false"), (end["Winner"], end["WinnerPercent"], end["TotalVotes"], end["Status"], end["IsTie"]));
        Assert.Equal("ended", Poll!.State);
        Assert.Equal(["a"], Poll.WinnerIds);
        Assert.Equal(3, Poll.Options[0].Count);
    }

    [Fact]
    public async Task LateArchivedRepeat_DoesNotReplaceANewerPoll()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        await _sut.OnPollAsync(PollEvent(1, 0, "terminated"));
        await _sut.OnPollAsync(PollEvent(id: "p2", startedAfter: 70), started: true);
        await _sut.OnPollAsync(PollEvent(1, 0, "archived"));
        Assert.Equal("p2", Poll!.Id);
    }

    [Theory]
    [InlineData(60, "completed")]
    [InlineData(20, "terminated")]
    public async Task ArchivedOnItsOwn_DependsOnWhenItEnded(int endedAfter, string expected)
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        var end = PollEvent(1, 0, "archived");
        end.EndedAt = Start.AddSeconds(endedAfter);
        end.EndsAt = null;
        await _sut.OnPollAsync(end);
        Assert.Equal(expected, _fired[^1].Variables["Status"]);
    }

    [Fact]
    public async Task LateStart_StillRunsItsTriggerOnce_AndKeepsTheNewerVotes()
    {
        await _sut.OnPollAsync(PollEvent(3, 1));
        await _sut.OnPollAsync(PollEvent(), started: true);
        await _sut.OnPollAsync(PollEvent(), started: true);
        Assert.Equal([TwitchVoteEvents.PollBegin], Names);
        Assert.Equal([3L, 1L], Poll!.Options.Select(o => o.Count));
    }

    [Fact]
    public async Task ResultThatCouldNotBeSent_IsSentAgainOnce()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        _messenger.TryAddToQueue(Arg.Any<string>(), Arg.Any<string>()).Returns(false);
        await _sut.OnPollAsync(PollEvent(3, 1, "completed"));
        _messenger.TryAddToQueue(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _messenger.ClearReceivedCalls();

        for (var i = 0; i < 5; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(10);
        }

        await _messenger.Received(1).TryAddToQueue(WsTopics.Votes, Arg.Is<string>(m => m.Contains("\"state\":\"ended\"")));
    }

    [Fact]
    public async Task TiedPoll_HasBothWinners()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        await _sut.OnPollAsync(PollEvent(2, 2, "completed"));
        Assert.Equal(["a", "b"], Poll!.WinnerIds);
        Assert.Equal(("Golf & Racing", "true"), (_fired[^1].Variables["Winner"], _fired[^1].Variables["IsTie"]));
    }

    [Fact]
    public async Task PollWithoutVotes_HasNoWinner()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        await _sut.OnPollAsync(PollEvent(0, 0, "completed"));
        Assert.Empty(Poll!.WinnerIds);
        Assert.Equal("", _fired[^1].Variables["Winner"]);
    }

    [Fact]
    public async Task LeadChange_SkipsTheFirstLeaderAndTies_AndIsLimited()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        _fired.Clear();
        _clock.Advance(TimeSpan.FromSeconds(6));
        await _sut.OnPollAsync(PollEvent(1, 0));
        await _sut.OnPollAsync(PollEvent(1, 1));
        Assert.Empty(_fired);

        await _sut.OnPollAsync(PollEvent(1, 2));
        var change = Assert.Single(_fired);
        Assert.Equal((TwitchVoteEvents.PollLeadChanged, "Racing", "Golf"), (change.Name, change.Variables["Leader"], change.Variables["PreviousLeader"]));

        await _sut.OnPollAsync(PollEvent(3, 2));
        Assert.Single(_fired);
        _clock.Advance(TimeSpan.FromSeconds(5));
        await _sut.OnPollAsync(PollEvent(4, 2));
        Assert.Equal(2, _fired.Count);
        Assert.Equal("Golf", _fired[^1].Variables["Leader"]);
    }

    [Fact]
    public async Task EndingSoon_FiresOncePerChosenTime_AndSkipsOnesLongerThanThePoll()
    {
        _actions.GetEndingSoonSecondsAsync(TwitchVoteEvents.PollEndingSoon).Returns([90, 60, 30, 10]);
        await _sut.OnPollAsync(PollEvent(), started: true);
        _fired.Clear();

        for (var i = 0; i < 55; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Yield();
        }

        await WaitFor(() => _fired.Count == 2);
        Assert.Equal(["30", "10"], _fired.Select(f => f.Variables["SecondsRemaining"]));
    }

    [Fact]
    public async Task Prediction_LocksThenResolves_AndLateProgressKeepsItLocked()
    {
        await _sut.OnPredictionAsync(PredictionEvent(), started: true);
        await _sut.OnPredictionAsync(PredictionEvent(100, 300, withClose: false), locked: true);
        await _sut.OnPredictionAsync(PredictionEvent(150, 300));
        Assert.Equal("locked", Prediction!.State);
        Assert.Equal(150, Prediction.Options[0].Count);

        await _sut.OnPredictionAsync(PredictionEvent(150, 300, "resolved", "y", withClose: false));
        Assert.Equal([TwitchVoteEvents.PredictionBegin, TwitchVoteEvents.PredictionLock, TwitchVoteEvents.PredictionEnd], Names);
        var end = _fired[^1].Variables;
        Assert.Equal(("Yes", "33", "450", "3", "120"), (end["Winner"], end["WinnerPercent"], end["TotalPoints"], end["TotalUsers"], end["DurationSeconds"]));
        Assert.Equal(["y"], Prediction!.WinnerIds);
    }

    [Fact]
    public async Task CancelledPrediction_HasNoWinner()
    {
        await _sut.OnPredictionAsync(PredictionEvent(), started: true);
        await _sut.OnPredictionAsync(PredictionEvent(100, 50, "canceled", "", withClose: false));
        Assert.Empty(Prediction!.WinnerIds);
        Assert.Equal(("canceled", ""), (_fired[^1].Variables["Status"], _fired[^1].Variables["Winner"]));
    }

    [Fact]
    public async Task Sync_AfterARestart_RestoresThePollWithoutTriggers()
    {
        _twitch.GetLatestPollAsync().Returns(HelixPoll("ACTIVE", null));
        await _sut.SyncAsync();
        Assert.Equal(("active", Start.AddSeconds(60)), (Poll!.State, Poll.ClosesAtUtc));
        Assert.Empty(_fired);
    }

    [Fact]
    public async Task Sync_OfAnOldResult_KeepsItsRealEndTime()
    {
        _twitch.GetLatestPollAsync().Returns(HelixPoll("COMPLETED", Start.AddDays(-1)));
        await _sut.SyncAsync();
        Assert.Equal(Start.AddDays(-1), Poll!.EndedAtUtc);
        Assert.Empty(_fired);
    }

    [Fact]
    public async Task Sync_RunsTheEndTriggerForATrackedPrediction()
    {
        await _sut.OnPredictionAsync(PredictionEvent(), started: true);
        _twitch.GetLatestPredictionAsync().Returns(new Prediction("x1", "Win?",
            [new("y", "Yes", "BLUE", 1, 10), new("n", "No", "PINK", 1, 20)], "RESOLVED", "n", 120, Start, Start.AddSeconds(5), Start.AddSeconds(9)));
        await _sut.SyncAsync();
        Assert.Equal(TwitchVoteEvents.PredictionEnd, Names.Last());
        Assert.Equal("blue", Prediction!.Options[0].Color);
    }

    [Fact]
    public async Task Sync_IgnoresTwitchFailures()
    {
        _twitch.GetLatestPollAsync().Returns<Task<Poll?>>(_ => throw new HttpRequestException("down"));
        _twitch.GetLatestPredictionAsync().Returns(new Prediction("x1", "Win?", [], "LOCKED", null, 120, Start, Start, null));
        await _sut.SyncAsync();
        Assert.Null(Poll);
        Assert.Equal("locked", Prediction!.State);
    }

    [Fact]
    public async Task OverduePoll_IsCheckedWithTwitch()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        _twitch.GetLatestPollAsync().Returns(HelixPoll("COMPLETED", Start.AddSeconds(60)));
        for (var i = 0; i < 72; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Yield();
        }

        await WaitFor(() => Poll!.State == "ended");
        await WaitFor(() => Names.Contains(TwitchVoteEvents.PollEnd));
    }

    [Theory]
    [InlineData(TwitchVoteKind.Poll)]
    [InlineData(TwitchVoteKind.Prediction)]
    public async Task Test_PlaysToTheEndWithoutTriggers(TwitchVoteKind kind)
    {
        Assert.True(await _sut.StartTestAsync(kind));
        await WaitFor(() => _sut.GetSnapshot(kind).Vote != null);
        for (var i = 0; i < 300 && _sut.GetSnapshot(kind).Vote!.State != "ended"; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(0.5));
            await Task.Delay(1);
        }

        Assert.Equal("ended", _sut.GetSnapshot(kind).Vote!.State);
        Assert.Single(_sut.GetSnapshot(kind).Vote!.WinnerIds);
        Assert.Empty(_fired);
    }

    [Theory]
    [InlineData(TwitchVoteKind.Poll, null, 3)]
    [InlineData(TwitchVoteKind.Poll, 2, 2)]
    [InlineData(TwitchVoteKind.Poll, 99, 5)]
    [InlineData(TwitchVoteKind.Prediction, null, 2)]
    [InlineData(TwitchVoteKind.Prediction, 10, 10)]
    public async Task Test_UsesTheChosenNumberOfOptions(TwitchVoteKind kind, int? options, int expected)
    {
        await _sut.StartTestAsync(kind, options);
        await WaitFor(() => _sut.GetSnapshot(kind).Vote != null);
        Assert.Equal(expected, _sut.GetSnapshot(kind).Vote!.Options.Count);
    }

    [Fact]
    public async Task Test_IsRefusedDuringARealPoll_AndARealPollReplacesATest()
    {
        await _sut.StartTestAsync(TwitchVoteKind.Poll);
        await WaitFor(() => Poll != null);
        await _sut.OnPollAsync(PollEvent(startedAfter: -5), started: true);
        Assert.Equal("p1", Poll!.Id);
        _clock.Advance(TimeSpan.FromSeconds(3));
        await Task.Delay(20);
        Assert.Equal("p1", Poll!.Id);
        Assert.False(await _sut.StartTestAsync(TwitchVoteKind.Poll));
        Assert.True(await _sut.StartTestAsync(TwitchVoteKind.Prediction));
    }

    [Fact]
    public async Task Updates_AreSentOnTheVotesTopic()
    {
        await _sut.OnPollAsync(PollEvent(), started: true);
        await _messenger.Received(1).TryAddToQueue(WsTopics.Votes, Arg.Is<string>(m => m.Contains("\"kind\":\"poll\"") && m.Contains("\"state\":\"active\"")));
        Assert.Contains(WsTopics.Votes, WsTopics.All);
    }

    [Theory]
    [InlineData("", "30", true)]
    [InlineData("", "10", false)]
    [InlineData("{\"SecondsRemaining\":10}", "10", true)]
    [InlineData("{\"SecondsRemaining\":10}", "30", false)]
    public void EndingSoonTrigger_MatchesOnlyItsOwnTime(string configuration, string seconds, bool expected) =>
        Assert.Equal(expected, TwitchEventTriggerConfig.FromJson(configuration).Matches(new ConcurrentDictionary<string, string> { ["SecondsRemaining"] = seconds }));

    [Theory]
    [InlineData("{}", "canceled", true)]
    [InlineData("{\"EndStatuses\":[\"resolved\"]}", "resolved", true)]
    [InlineData("{\"EndStatuses\":[\"resolved\"]}", "canceled", false)]
    public void EndTrigger_CanBeLimitedToHowItEnded(string configuration, string status, bool expected) =>
        Assert.Equal(expected, TwitchEventTriggerConfig.FromJson(configuration).Matches(new ConcurrentDictionary<string, string> { ["Status"] = status }));

    private static Poll HelixPoll(string status, DateTimeOffset? endedAt) =>
        new("p1", "Next game?", [new("a", "Golf", 2), new("b", "Racing", 1)], status, 60, Start, endedAt);
}
