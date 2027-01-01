using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Models;

// One row per stream. Going live again soon after a crash continues the same row.
[Table("ChannelStreams")]
[Index(nameof(StartedAtUtc))]
public class ChannelStream
{
    [Key]
    public Guid Id { get; set; }

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastOnlineAtUtc { get; set; } = DateTime.UtcNow;
}
