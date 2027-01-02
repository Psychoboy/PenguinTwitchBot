namespace PenguinTwitchBot.TwitchApi.Models.Polls;

/// <param name="Status">ACTIVE, COMPLETED, TERMINATED, ARCHIVED, MODERATED or INVALID.</param>
public sealed record Poll(
    string Id,
    string Title,
    IReadOnlyList<PollChoice> Choices,
    string Status,
    int DurationSeconds,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt);

public sealed record PollChoice(string Id, string Title, long Votes);
