namespace PenguinTwitchBot.Bot.Events
{
    public class CustomPowerUpRedemptionEventArgs
    {
        public string RedemptionId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string RewardId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Prompt { get; set; } = string.Empty;
        public int Bits { get; set; }
        public string UserInput { get; set; } = string.Empty;
    }
}
