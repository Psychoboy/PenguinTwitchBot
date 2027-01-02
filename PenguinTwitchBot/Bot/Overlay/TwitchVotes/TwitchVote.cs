using PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel;
using PenguinTwitchBot.TwitchApi.Models.Polls;
using PenguinTwitchBot.TwitchApi.Models.Predictions;

namespace PenguinTwitchBot.Bot.Overlay.TwitchVotes;

public enum TwitchVoteKind { Poll, Prediction }

public enum TwitchVoteState { Active, Locked, Ended }

/// <param name="Count">Votes for a poll, channel points for a prediction.</param>
public sealed record TwitchVoteOption(string Id, string Title, string Color, long Count, long Users = 0);

/// <summary>A poll or a prediction; both go through the same steps.</summary>
public sealed record TwitchVote
{
    public const string Completed = "completed";
    public const string Terminated = "terminated";
    public const string Resolved = "resolved";
    public const string Canceled = "canceled";
    private const string Archived = "archived";

    // A poll that ran its full length can be stamped slightly before its planned end.
    private static readonly TimeSpan EndTolerance = TimeSpan.FromSeconds(2);

    public required TwitchVoteKind Kind { get; init; }
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required IReadOnlyList<TwitchVoteOption> Options { get; init; }
    public required TwitchVoteState State { get; init; }

    /// <summary>How it ended: completed, terminated, resolved or canceled. Empty until then.</summary>
    public string Status { get; init; } = "";
    public string? WinningOptionId { get; init; }
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>When voting closes.</summary>
    public DateTimeOffset? ClosesAt { get; init; }
    public DateTimeOffset? EndedAt { get; init; }
    public bool IsTest { get; init; }

    public long Total => Options.Sum(o => o.Count);

    /// <summary>More than one when tied, none before the first vote.</summary>
    public IReadOnlyList<TwitchVoteOption> Leaders
    {
        get
        {
            var top = Options.Count == 0 ? 0 : Options.Max(o => o.Count);
            return top == 0 ? [] : Options.Where(o => o.Count == top).ToList();
        }
    }

    public IReadOnlyList<TwitchVoteOption> Winners =>
        State != TwitchVoteState.Ended || Status == Canceled ? []
        : Kind == TwitchVoteKind.Poll ? Leaders
        : Options.Where(o => o.Id == WinningOptionId).ToList();

    public double Percent(TwitchVoteOption option) => Total == 0 ? 0 : option.Count * 100d / Total;

    public static TwitchVote From(ChannelPoll poll) => new()
    {
        Kind = TwitchVoteKind.Poll,
        Id = poll.Id,
        Title = poll.Title,
        Options = poll.Choices.Select(c => new TwitchVoteOption(c.Id, c.Title, "", c.Votes ?? 0)).ToList(),
        State = poll.Status == null ? TwitchVoteState.Active : TwitchVoteState.Ended,
        Status = PollStatus(poll.Status),
        StartedAt = poll.StartedAt,
        ClosesAt = poll.EndsAt,
        EndedAt = poll.EndedAt
    };

    public static TwitchVote From(ChannelPrediction prediction, bool locked) => new()
    {
        Kind = TwitchVoteKind.Prediction,
        Id = prediction.Id,
        Title = prediction.Title,
        Options = prediction.Outcomes.Select(o => new TwitchVoteOption(o.Id, o.Title, o.Color.ToLowerInvariant(), o.ChannelPoints ?? 0, o.Users ?? 0)).ToList(),
        State = prediction.Status != null ? TwitchVoteState.Ended : locked ? TwitchVoteState.Locked : TwitchVoteState.Active,
        Status = prediction.Status?.ToLowerInvariant() ?? "",
        WinningOptionId = prediction.WinningOutcomeId,
        StartedAt = prediction.StartedAt,
        ClosesAt = prediction.LockedAt ?? prediction.LocksAt,
        EndedAt = prediction.EndedAt
    };

    public static TwitchVote From(Poll poll)
    {
        var active = poll.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase);
        var closesAt = poll.StartedAt.AddSeconds(poll.DurationSeconds);
        return new TwitchVote
        {
            Kind = TwitchVoteKind.Poll,
            Id = poll.Id,
            Title = poll.Title,
            Options = poll.Choices.Select(c => new TwitchVoteOption(c.Id, c.Title, "", c.Votes)).ToList(),
            State = active ? TwitchVoteState.Active : TwitchVoteState.Ended,
            Status = active ? "" : PollStatus(poll.Status),
            StartedAt = poll.StartedAt,
            ClosesAt = closesAt,
            EndedAt = poll.EndedAt
        };
    }

    public static TwitchVote From(Prediction prediction)
    {
        var state = prediction.Status.ToUpperInvariant() switch
        {
            "ACTIVE" => TwitchVoteState.Active,
            "LOCKED" => TwitchVoteState.Locked,
            _ => TwitchVoteState.Ended
        };
        return new TwitchVote
        {
            Kind = TwitchVoteKind.Prediction,
            Id = prediction.Id,
            Title = prediction.Title,
            Options = prediction.Outcomes.Select(o => new TwitchVoteOption(o.Id, o.Title, o.Color.ToLowerInvariant(), o.ChannelPoints, o.Users)).ToList(),
            State = state,
            Status = state == TwitchVoteState.Ended ? prediction.Status.ToLowerInvariant() : "",
            WinningOptionId = prediction.WinningOutcomeId,
            StartedAt = prediction.CreatedAt,
            ClosesAt = prediction.LockedAt ?? prediction.CreatedAt.AddSeconds(prediction.WindowSeconds),
            EndedAt = prediction.EndedAt
        };
    }

    /// <summary>
    /// "archived" only says the poll was put away, so the times tell whether it ran its full length.
    /// Call it once <see cref="ClosesAt"/> is known, because Twitch leaves that out when a poll ends.
    /// </summary>
    public TwitchVote ResolveArchived() =>
        Status != Archived ? this : this with { Status = EndedAt + EndTolerance >= ClosesAt ? Completed : Terminated };

    private static string PollStatus(string? status) => status?.ToLowerInvariant() switch
    {
        null => "",
        Completed => Completed,
        Archived => Archived,
        _ => Terminated
    };
}
