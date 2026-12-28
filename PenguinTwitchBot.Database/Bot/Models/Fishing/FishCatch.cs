using System.ComponentModel.DataAnnotations;

namespace PenguinTwitchBot.Database.Bot.Models.Fishing
{
    public class FishCatch
    {
        [Key]
        public Guid Id { get; set; }

        [MaxLength(255)]
        public string UserId { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;
        public Guid FishTypeId { get; set; }
        public virtual FishType? FishType { get; set; }
        public int Stars { get; set; } = 1;
        public double Weight { get; set; } = 0;
        public int GoldEarned { get; set; } = 0;
        public DateTime CaughtAt { get; set; } = DateTime.UtcNow;

        // Null means the catch predates this being recorded.
        public bool? FrenzyActive { get; set; }
        public bool? BoostModeActive { get; set; }
        public bool? IsExtraCatch { get; set; }

        // Null when nothing was eaten, or when IsExtraCatch is null too.
        public Guid? EatenFishTypeId { get; set; }
    }
}
