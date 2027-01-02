namespace PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel
{
    /// <summary>Shared by poll begin, progress and end. Begin has no vote counts; only end has a status.</summary>
    public sealed class ChannelPoll
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public IReadOnlyList<PollChoice> Choices { get; set; } = [];

        public DateTimeOffset StartedAt { get; set; }

        public DateTimeOffset? EndsAt { get; set; }

        public DateTimeOffset? EndedAt { get; set; }

        /// <summary>completed, terminated or archived.</summary>
        public string? Status { get; set; }
    }

    public sealed class PollChoice
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public long? Votes { get; set; }
    }
}
