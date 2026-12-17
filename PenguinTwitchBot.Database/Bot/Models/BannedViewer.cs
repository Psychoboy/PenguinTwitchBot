using System.Text.Json.Serialization;

namespace PenguinTwitchBot.Database.Bot.Models
{
    [IndexAttribute(nameof(UserId))]
    public class BannedViewer
    {
        [Key]
        public Guid Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        [Unicode(true)]
        public string Username { get; set; } = "";
        public string Reason { get; set; } = "";
    }
}
