using PenguinTwitchBot.TwitchApi.EventSub.Models.Bits;

namespace PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel
{
    public sealed class ChannelCustomPowerUpRedemption
    {
        public string Id { get; set; } = string.Empty;
        public string BroadcasterUserId { get; set; } = string.Empty;
        public string BroadcasterUserLogin { get; set; } = string.Empty;
        public string BroadcasterUserName { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string UserLogin { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? UserInput { get; set; }
        public string Status { get; set; } = string.Empty;
        public RedeemedCustomPowerUp CustomPowerUp { get; set; } = new();
        public DateTimeOffset RedeemedAt { get; set; }
    }
}
