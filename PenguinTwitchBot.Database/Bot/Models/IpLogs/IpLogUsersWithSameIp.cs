namespace PenguinTwitchBot.Database.Bot.Models.IpLogs
{
    public class IpLogUsersWithSameIp
    {
        public string User1 { get; set; } = null!;
        public string User2 { get; set;} = null!;
        public string User1Id { get; set; } = string.Empty;
        public string User2Id { get; set; } = string.Empty;
    }
}
