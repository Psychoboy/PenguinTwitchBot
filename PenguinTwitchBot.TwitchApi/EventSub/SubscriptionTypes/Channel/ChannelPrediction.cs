namespace PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel
{
    /// <summary>Shared by prediction begin, progress, lock and end. Begin has no totals; only end has a status.</summary>
    public sealed class ChannelPrediction
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public IReadOnlyList<PredictionOutcome> Outcomes { get; set; } = [];

        public DateTimeOffset StartedAt { get; set; }

        public DateTimeOffset? LocksAt { get; set; }

        public DateTimeOffset? LockedAt { get; set; }

        public DateTimeOffset? EndedAt { get; set; }

        /// <summary>resolved or canceled.</summary>
        public string? Status { get; set; }

        public string? WinningOutcomeId { get; set; }
    }

    public sealed class PredictionOutcome
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        /// <summary>blue or pink.</summary>
        public string Color { get; set; } = string.Empty;

        public long? Users { get; set; }

        public long? ChannelPoints { get; set; }
    }
}
