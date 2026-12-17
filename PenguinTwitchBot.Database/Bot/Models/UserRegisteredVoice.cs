namespace PenguinTwitchBot.Database.Bot.Models
{
    public class UserRegisteredVoice : BaseVoice
    {
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = default!;
    }
}
