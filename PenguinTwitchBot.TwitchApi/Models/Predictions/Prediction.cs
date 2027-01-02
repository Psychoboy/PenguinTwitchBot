namespace PenguinTwitchBot.TwitchApi.Models.Predictions;

/// <param name="Status">ACTIVE, LOCKED, RESOLVED or CANCELED.</param>
public sealed record Prediction(
    string Id,
    string Title,
    IReadOnlyList<PredictionOutcome> Outcomes,
    string Status,
    string? WinningOutcomeId,
    int WindowSeconds,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LockedAt,
    DateTimeOffset? EndedAt);

public sealed record PredictionOutcome(string Id, string Title, string Color, long Users, long ChannelPoints);
