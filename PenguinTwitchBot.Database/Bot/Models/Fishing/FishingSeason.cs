using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Models.Fishing
{
    [Table("FishingSeasons")]
    [Index(nameof(EndedAtUtc))]
    public class FishingSeason
    {
        [Key]
        public Guid Id { get; set; }

        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public DateTime StartedAtUtc { get; set; }
        public DateTime EndedAtUtc { get; set; }
        public int PlayerCount { get; set; }
        public int TotalCatches { get; set; }
        public long TotalGold { get; set; }

        public ICollection<FishingSeasonStanding> Standings { get; set; } = [];
        public ICollection<FishingSeasonPlayer> Players { get; set; } = [];
    }

    // Copies everything it shows, so it outlives the reset and later fish edits.
    [Table("FishingSeasonStandings")]
    [Index(nameof(FishingSeasonId), nameof(Board), nameof(Rank))]
    public class FishingSeasonStanding
    {
        [Key]
        public Guid Id { get; set; }

        public Guid FishingSeasonId { get; set; }
        public FishingSeason? FishingSeason { get; set; }

        [MaxLength(40)]
        public string Board { get; set; } = string.Empty;

        public int Rank { get; set; }

        [MaxLength(255)]
        public string UserId { get; set; } = string.Empty;

        [MaxLength(255)]
        public string Username { get; set; } = string.Empty;

        public double Value { get; set; }

        // Only on boards that rank single catches.
        [MaxLength(255)]
        public string? FishName { get; set; }
        public int? Stars { get; set; }
    }

    [Table("FishingSeasonPlayers")]
    [Index(nameof(FishingSeasonId), nameof(UserId), IsUnique = true)]
    [Index(nameof(UserId))]
    public class FishingSeasonPlayer
    {
        [Key]
        public Guid Id { get; set; }

        public Guid FishingSeasonId { get; set; }
        public FishingSeason? FishingSeason { get; set; }

        [MaxLength(255)]
        public string UserId { get; set; } = string.Empty;

        [MaxLength(255)]
        public string Username { get; set; } = string.Empty;

        public int GoldRank { get; set; }
        public long Gold { get; set; }
        public int Catches { get; set; }
        public int Species { get; set; }
        public double HeaviestWeight { get; set; }

        [MaxLength(255)]
        public string HeaviestFishName { get; set; } = string.Empty;
    }
}
