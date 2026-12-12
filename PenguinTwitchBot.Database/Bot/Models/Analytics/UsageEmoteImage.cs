using System.ComponentModel.DataAnnotations;

namespace PenguinTwitchBot.Database.Bot.Models.Analytics
{
    public class UsageEmoteImage
    {
        [Key]
        [MaxLength(128)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(512)]
        public string ImageUrl { get; set; } = string.Empty;

        public DateTime LastSeenUtc { get; set; }
    }
}
