using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Models.Games;

[Table("GameNights")]
[Index(nameof(StartedAtUtc))]
public class GameNight
{
    [Key]
    public Guid Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    // Comma separated ScoredGames keys.
    [MaxLength(255)]
    public string Games { get; set; } = string.Empty;

    // Comma separated points for 1st, 2nd and so on; the last is for everyone after that.
    [MaxLength(255)]
    public string PlacePoints { get; set; } = string.Empty;

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAtUtc { get; set; }

    public ICollection<GameNightStanding> Standings { get; set; } = [];
}

[Table("GameNightStandings")]
[Index(nameof(GameNightId), nameof(Place))]
public class GameNightStanding
{
    [Key]
    public Guid Id { get; set; }

    public Guid GameNightId { get; set; }
    public GameNight? GameNight { get; set; }
    public int Place { get; set; }

    [MaxLength(255)]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(255)]
    public string Username { get; set; } = string.Empty;

    public int Points { get; set; }
    public int Rounds { get; set; }
    public int RoundWins { get; set; }
}
