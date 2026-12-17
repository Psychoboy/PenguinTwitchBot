namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingPricingSettings
    {
        public int TargetWeeks { get; init; } = 26;
        public string PlayerGroup { get; init; } = FishingPlayerGroups.Regular;
        public int HistoryDays { get; init; } = 90;

        /// <summary>Share of casts made during a frenzy or Boost Mode. Null uses what was recorded.</summary>
        public double? BonusTimePercent { get; init; }
        public double BonusLuckMultiplier { get; init; } = 2.0;

        public FishingPricingSettings Normalize() => this with
        {
            TargetWeeks = Math.Clamp(TargetWeeks, 1, 260),
            PlayerGroup = FishingPlayerGroups.All.FirstOrDefault(x => x.Equals(PlayerGroup, StringComparison.OrdinalIgnoreCase)) ?? FishingPlayerGroups.Regular,
            HistoryDays = Math.Clamp(HistoryDays, 14, 730),
            BonusTimePercent = BonusTimePercent.HasValue ? Math.Clamp(BonusTimePercent.Value, 0, 100) : null,
            BonusLuckMultiplier = Math.Clamp(BonusLuckMultiplier, 1, 10)
        };
    }

    public enum FishingHabitsSource
    {
        Recent,
        Saved,
        Default
    }

    /// <param name="CurrentWeeks">Null when the set can never be earned.</param>
    /// <param name="RecommendedWeeks">Null when the set can never be earned.</param>
    public sealed record FishingSetWeeks(string Group, double? CurrentWeeks, double? RecommendedWeeks);

    public sealed record FishingSetPlan(int Set, List<string> Items, List<FishingSetWeeks> Weeks);

    public sealed record FishingPricingPlan(
        FishingPricingSettings Settings,
        FishingHabitsSource HabitsSource,
        FishingHabits Habits,
        double BonusTimePercent,
        Dictionary<string, int> Prices,
        List<FishingSetPlan> Sets);
}
