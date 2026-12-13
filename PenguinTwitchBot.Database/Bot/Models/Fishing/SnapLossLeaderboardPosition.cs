namespace PenguinTwitchBot.Database.Bot.Models.Fishing
{
    public class SnapLossLeaderboardPosition
    {
        public int Rank { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal TotalGoldLost { get; set; }
        public int TotalItemsLost { get; set; }
        public int SnapCount { get; set; }
    }
}
