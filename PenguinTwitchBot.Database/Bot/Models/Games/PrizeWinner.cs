using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Models.Games;

[Table("PrizeWinners")]
[Index(nameof(Game), nameof(WonAtUtc))]
public class PrizeWinner
{
    [Key]
    public Guid Id { get; set; }

    [MaxLength(40)]
    public string Game { get; set; } = string.Empty;

    // The wheel or prize set.
    [MaxLength(255)]
    public string SourceName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Label { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Value { get; set; } = string.Empty;

    // Null when a prize was drawn rather than a viewer.
    [MaxLength(255)]
    public string? UserId { get; set; }

    [MaxLength(255)]
    public string? Username { get; set; }

    public DateTime WonAtUtc { get; set; } = DateTime.UtcNow;
}
