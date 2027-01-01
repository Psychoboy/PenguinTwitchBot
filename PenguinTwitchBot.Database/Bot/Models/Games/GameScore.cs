using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Models.Games;

[Table("GameScores")]
[Index(nameof(Game), nameof(UserId))]
[Index(nameof(UserId))]
[Index(nameof(PlayedAtUtc))]
[Index(nameof(RoundId))]
public class GameScore
{
    [Key]
    public Guid Id { get; set; }

    // A ScoredGames key. Each racing mode is its own game.
    [MaxLength(40)]
    public string Game { get; set; } = string.Empty;

    [MaxLength(255)]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(255)]
    public string Username { get; set; } = string.Empty;

    public int Score { get; set; }
    public bool IsWin { get; set; }
    public bool IsBullseye { get; set; }
    public int? Placement { get; set; }
    public double? TimeSeconds { get; set; }

    // Null when played outside a round.
    [MaxLength(64)]
    public string? RoundId { get; set; }

    public bool IsPersonalBest { get; set; }
    public bool IsChannelRecord { get; set; }
    public DateTime PlayedAtUtc { get; set; } = DateTime.UtcNow;
}
