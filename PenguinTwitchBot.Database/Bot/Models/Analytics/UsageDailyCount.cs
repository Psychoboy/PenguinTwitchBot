using System.ComponentModel.DataAnnotations;

namespace PenguinTwitchBot.Database.Bot.Models.Analytics
{
    public class UsageDailyCount
    {
        [Key]
        public Guid Id { get; set; }

        public DateTime Day { get; set; }

        [MaxLength(32)]
        public string Category { get; set; } = string.Empty;

        [MaxLength(128)]
        public string Item { get; set; } = string.Empty;

        [MaxLength(64)]
        public string Viewer { get; set; } = string.Empty;

        public long Count { get; set; }
    }
}
