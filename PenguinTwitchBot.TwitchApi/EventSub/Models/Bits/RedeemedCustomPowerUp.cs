namespace PenguinTwitchBot.TwitchApi.EventSub.Models.Bits
{
    public class RedeemedCustomPowerUp
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public int Bits { get; set; }
        public string? Prompt { get; set; }
    }
}
