namespace PenguinTwitchBot.Models
{
    public class LeaderPosition
    {
        public int Rank { get; set; }
        public string UserId { get; set; } = "";
        public string Name { get; set; } = "";
        public long Amount { get; set; }
    }
}
