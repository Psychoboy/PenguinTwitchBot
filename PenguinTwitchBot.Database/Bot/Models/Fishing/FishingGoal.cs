using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Database.Bot.Models.Fishing
{
    [JsonConverter(typeof(JsonStringEnumConverter<FishingGoalType>))]
    public enum FishingGoalType
    {
        Catches = 0,
        Species = 1,
        Gold = 2,
        SingleWeight = 3,
        Streak = 4
    }

    [JsonConverter(typeof(JsonStringEnumConverter<FishingGoalPeriod>))]
    public enum FishingGoalPeriod
    {
        Stream = 0,
        Week = 1,
        Season = 2
    }

    public sealed record FishingGoalPointReward(Guid PointTypeId, long Amount);

    [Table("FishingGoals")]
    public class FishingGoal
    {
        [Key]
        public Guid Id { get; set; }

        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public FishingGoalType Type { get; set; }
        public FishingGoalPeriod Period { get; set; }
        public double Target { get; set; } = 1;
        public FishRarity? MinRarity { get; set; }

        [MaxLength(128)]
        public string? Category { get; set; }

        public int? MinStars { get; set; }
        public int GoldReward { get; set; }
        public string? PointRewardsJson { get; set; }

        [NotMapped]
        public List<FishingGoalPointReward> PointRewards
        {
            get => string.IsNullOrWhiteSpace(PointRewardsJson) ? [] : JsonSerializer.Deserialize<List<FishingGoalPointReward>>(PointRewardsJson) ?? [];
            set => PointRewardsJson = value.Count == 0 ? null : JsonSerializer.Serialize(value);
        }

        public bool Enabled { get; set; } = true;
        public int SortOrder { get; set; }
    }

    // Copies the name so a deleted goal still shows in credits and history.
    [Table("FishingGoalCompletions")]
    [Index(nameof(FishingGoalId), nameof(UserId), nameof(PeriodKey), IsUnique = true)]
    [Index(nameof(UserId))]
    [Index(nameof(CompletedAtUtc))]
    public class FishingGoalCompletion
    {
        [Key]
        public Guid Id { get; set; }

        public Guid FishingGoalId { get; set; }

        [MaxLength(100)]
        public string GoalName { get; set; } = string.Empty;

        [MaxLength(255)]
        public string UserId { get; set; } = string.Empty;

        [MaxLength(255)]
        public string Username { get; set; } = string.Empty;

        [MaxLength(64)]
        public string PeriodKey { get; set; } = string.Empty;

        public int GoldAwarded { get; set; }
        public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
