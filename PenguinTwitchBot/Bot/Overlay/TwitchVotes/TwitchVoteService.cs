using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel;

namespace PenguinTwitchBot.Bot.Overlay.TwitchVotes;

public interface ITwitchVoteService
{
    Task OnPollAsync(ChannelPoll poll, bool started = false);
    Task OnPredictionAsync(ChannelPrediction prediction, bool started = false, bool locked = false);

    /// <summary>Catches up with Twitch after connecting. Never throws.</summary>
    Task SyncAsync();

    TwitchVoteSnapshot GetSnapshot(TwitchVoteKind kind);

    /// <summary>Plays a fake event on the overlay without running triggers. False while a real one is running.</summary>
    Task<bool> StartTestAsync(TwitchVoteKind kind, int? optionCount = null);
}

public sealed record TwitchVoteSnapshot(string Type, string Kind, DateTimeOffset ServerNowUtc, TwitchVoteSnapshotVote? Vote);

public sealed record TwitchVoteSnapshotVote(
    string Id,
    string Title,
    string State,
    string Status,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? ClosesAtUtc,
    DateTimeOffset? EndedAtUtc,
    IReadOnlyList<string> WinnerIds,
    IReadOnlyList<TwitchVoteOption> Options);

/// <summary>Follows the channel's current poll and prediction for the overlay widgets and the triggers.</summary>
public sealed class TwitchVoteService(
    ITwitchService twitchService,
    ITwitchEventActionHandler actionHandler,
    IWebSocketMessenger messenger,
    TimeProvider clock,
    ILogger<TwitchVoteService> logger) : ITwitchVoteService, IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan OverdueAfter = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan OverdueRetry = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LeadChangeGap = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Tracker _poll = new();
    private readonly Tracker _prediction = new();
    private ITimer? _timer;
    private int _ticking;

    private sealed class Tracker
    {
        public volatile TwitchVote? Vote;
        public string? LastBegunId;
        public string? LastEndedId;
        public string? LeaderId;
        public DateTimeOffset LastLeadChange;
        public DateTimeOffset NextOverdueCheck;
        public List<int> PendingSeconds = [];
        public CancellationTokenSource? Test;
        public bool Unsent;

        public bool IsRunning => Vote is { State: not TwitchVoteState.Ended, IsTest: false };
    }

    private sealed record PendingEvent(string Name, ConcurrentDictionary<string, string> Variables);

    public Task OnPollAsync(ChannelPoll poll, bool started = false) => ApplyAsync(TwitchVote.From(poll), started);

    public Task OnPredictionAsync(ChannelPrediction prediction, bool started = false, bool locked = false) =>
        ApplyAsync(TwitchVote.From(prediction, locked), started);

    public async Task SyncAsync()
    {
        await SyncAsync(TwitchVoteKind.Poll);
        await SyncAsync(TwitchVoteKind.Prediction);
    }

    private async Task SyncAsync(TwitchVoteKind kind)
    {
        try
        {
            TwitchVote? latest;
            if (kind == TwitchVoteKind.Poll)
                latest = await twitchService.GetLatestPollAsync() is { } poll ? TwitchVote.From(poll) : null;
            else
                latest = await twitchService.GetLatestPredictionAsync() is { } prediction ? TwitchVote.From(prediction) : null;
            if (latest != null) await ApplyAsync(latest, started: false, fromSync: true);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not get the latest {Kind} from Twitch", kind);
        }
    }

    public TwitchVoteSnapshot GetSnapshot(TwitchVoteKind kind)
    {
        // The time is read first, so a vote that ends meanwhile can't get a newer time than its result.
        var now = clock.GetUtcNow();
        var vote = For(kind).Vote;
        return new TwitchVoteSnapshot("vote_state", Name(kind), now, vote == null ? null : new TwitchVoteSnapshotVote(
            vote.Id,
            vote.Title,
            vote.State.ToString().ToLowerInvariant(),
            vote.Status,
            vote.StartedAt,
            vote.ClosesAt,
            vote.EndedAt,
            vote.Winners.Select(w => w.Id).ToList(),
            vote.Options));
    }

    private async Task ApplyAsync(TwitchVote incoming, bool started, bool fromSync = false)
    {
        var tracker = For(incoming.Kind);
        var isNew = tracker.Vote?.Id != incoming.Id;
        var seconds = isNew && incoming.State == TwitchVoteState.Active
            ? await actionHandler.GetEndingSoonSecondsAsync(TwitchVoteEvents.EndingSoon(incoming.Kind))
            : [];

        List<PendingEvent> events;
        await _lock.WaitAsync();
        try
        {
            events = Apply(tracker, incoming, started, fromSync, seconds);
            if (tracker.Vote?.Id != incoming.Id) return;
            await BroadcastAsync(incoming.Kind);
        }
        finally
        {
            _lock.Release();
        }

        await RunAsync(events);
    }

    private List<PendingEvent> Apply(Tracker tracker, TwitchVote incoming, bool started, bool fromSync, IReadOnlyCollection<int> seconds)
    {
        var now = clock.GetUtcNow();
        if (incoming.Id == tracker.LastEndedId) return [];

        StopTest(tracker);
        var current = tracker.Vote;
        var wasTracked = current?.Id == incoming.Id;
        if (!wasTracked && current != null && incoming.StartedAt < current.StartedAt) return [];

        var previousState = wasTracked ? current!.State : (TwitchVoteState?)null;
        if (wasTracked)
        {
            incoming = incoming with { ClosesAt = incoming.ClosesAt ?? current!.ClosesAt };
            if (current!.State == TwitchVoteState.Locked && incoming.State == TwitchVoteState.Active)
                incoming = incoming with { State = TwitchVoteState.Locked, ClosesAt = current.ClosesAt };
            // Totals never go down, so a lower one is an older update that arrived late.
            if (incoming.State != TwitchVoteState.Ended && incoming.Total < current.Total)
                incoming = incoming with { Options = current.Options };
        }
        else
        {
            tracker.LeaderId = null;
            tracker.LastLeadChange = default;
            tracker.NextOverdueCheck = default;
            tracker.PendingSeconds = seconds.Where(s => incoming.ClosesAt - now > TimeSpan.FromSeconds(s)).ToList();
        }

        incoming = incoming.ResolveArchived();

        // An event is ending right now, so the bot's own clock avoids a shortened result when the clocks differ.
        if (incoming.State == TwitchVoteState.Ended)
        {
            tracker.LastEndedId = incoming.Id;
            incoming = incoming with { EndedAt = fromSync ? incoming.EndedAt ?? now : now };
        }

        tracker.Vote = incoming;

        var events = new List<PendingEvent>();
        if (started && tracker.LastBegunId != incoming.Id)
        {
            tracker.LastBegunId = incoming.Id;
            Add(TwitchVoteEvents.Begin(incoming.Kind));
        }

        switch (incoming.State)
        {
            case TwitchVoteState.Active:
                CheckLeader(tracker, incoming, now, events);
                break;
            case TwitchVoteState.Locked when previousState != TwitchVoteState.Locked && (wasTracked || !fromSync):
                Add(TwitchVoteEvents.PredictionLock);
                break;
            case TwitchVoteState.Ended when wasTracked || !fromSync:
                Add(TwitchVoteEvents.End(incoming.Kind));
                break;
        }

        return events;

        void Add(string name) => events.Add(new PendingEvent(name, TwitchVoteEvents.Variables(incoming)));
    }

    private static void CheckLeader(Tracker tracker, TwitchVote vote, DateTimeOffset now, List<PendingEvent> events)
    {
        if (vote.Leaders is not [var leader] || leader.Id == tracker.LeaderId) return;

        var previous = vote.Options.FirstOrDefault(o => o.Id == tracker.LeaderId);
        if (previous != null)
        {
            // Checked again on the next update, so a lead that lasts is still reported.
            if (now - tracker.LastLeadChange < LeadChangeGap) return;
            tracker.LastLeadChange = now;
            var variables = TwitchVoteEvents.Variables(vote);
            variables["PreviousLeader"] = previous.Title;
            events.Add(new PendingEvent(TwitchVoteEvents.LeadChanged(vote.Kind), variables));
        }

        tracker.LeaderId = leader.Id;
    }

    private async Task TickAsync()
    {
        if (Interlocked.Exchange(ref _ticking, 1) == 1) return;
        try
        {
            var events = new List<PendingEvent>();
            var overdue = new List<TwitchVoteKind>();
            await _lock.WaitAsync();
            try
            {
                var now = clock.GetUtcNow();
                foreach (var kind in Enum.GetValues<TwitchVoteKind>())
                {
                    var tracker = For(kind);
                    if (tracker.Unsent) await BroadcastAsync(kind);
                    if (tracker.Vote is not { State: TwitchVoteState.Active, IsTest: false, ClosesAt: { } closesAt } vote) continue;

                    var left = closesAt - now;
                    foreach (var seconds in tracker.PendingSeconds.Where(s => left <= TimeSpan.FromSeconds(s)).ToList())
                    {
                        tracker.PendingSeconds.Remove(seconds);
                        var variables = TwitchVoteEvents.Variables(vote);
                        variables["SecondsRemaining"] = seconds.ToString(CultureInfo.InvariantCulture);
                        events.Add(new PendingEvent(TwitchVoteEvents.EndingSoon(vote.Kind), variables));
                    }

                    if (-left >= OverdueAfter && now >= tracker.NextOverdueCheck)
                    {
                        tracker.NextOverdueCheck = now + OverdueRetry;
                        overdue.Add(vote.Kind);
                    }
                }
            }
            finally
            {
                _lock.Release();
            }

            await RunAsync(events);
            foreach (var kind in overdue) await SyncAsync(kind);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking the running poll and prediction");
        }
        finally
        {
            Interlocked.Exchange(ref _ticking, 0);
        }
    }

    private void UpdateTimer()
    {
        var running = _poll.IsRunning || _prediction.IsRunning || _poll.Unsent || _prediction.Unsent;
        if (running && _timer == null)
        {
            _timer = clock.CreateTimer(_ => _ = TickAsync(), null, TickInterval, TickInterval);
        }
        else if (!running)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    public async Task<bool> StartTestAsync(TwitchVoteKind kind, int? optionCount = null)
    {
        var tracker = For(kind);
        var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        await _lock.WaitAsync();
        try
        {
            if (tracker.IsRunning)
            {
                cancellation.Dispose();
                return false;
            }

            StopTest(tracker);
            tracker.Test = cancellation;
        }
        finally
        {
            _lock.Release();
        }

        _ = RunTestAsync(tracker, TwitchVoteTest.Create(kind, clock.GetUtcNow(), optionCount), token);
        return true;
    }

    private async Task RunTestAsync(Tracker tracker, IReadOnlyList<(TimeSpan Delay, TwitchVote Vote)> steps, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var (delay, vote) in steps)
            {
                if (delay > TimeSpan.Zero) await Task.Delay(delay, clock, cancellationToken);
                await _lock.WaitAsync(cancellationToken);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    tracker.Vote = vote.State == TwitchVoteState.Ended ? vote with { EndedAt = clock.GetUtcNow() } : vote;
                    await BroadcastAsync(vote.Kind);
                }
                finally
                {
                    _lock.Release();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // A real event or another test took over.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error running an overlay test");
        }
    }

    private static void StopTest(Tracker tracker)
    {
        tracker.Test?.Cancel();
        tracker.Test?.Dispose();
        tracker.Test = null;
        if (tracker.Vote?.IsTest == true) tracker.Vote = null;
    }

    private async Task BroadcastAsync(TwitchVoteKind kind)
    {
        var tracker = For(kind);
        tracker.Unsent = false;
        try
        {
            // Refused while alerts are paused, so the timer sends the latest state again later.
            tracker.Unsent = !await messenger.TryAddToQueue(WsTopics.Votes, JsonSerializer.Serialize(GetSnapshot(kind), JsonSerializerOptions.Web));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not send the {Kind} to the overlay", kind);
        }

        UpdateTimer();
    }

    private async Task RunAsync(List<PendingEvent> events)
    {
        foreach (var pending in events) await actionHandler.HandleVoteEventAsync(pending.Name, pending.Variables);
    }

    private Tracker For(TwitchVoteKind kind) => kind == TwitchVoteKind.Poll ? _poll : _prediction;

    private static string Name(TwitchVoteKind kind) => kind == TwitchVoteKind.Poll ? "poll" : "prediction";

    public void Dispose()
    {
        _timer?.Dispose();
        _poll.Test?.Cancel();
        _prediction.Test?.Cancel();
        _lock.Dispose();
    }
}
