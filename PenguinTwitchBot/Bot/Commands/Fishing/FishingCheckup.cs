namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public enum FishingCheckupStatus
    {
        Unknown,
        Good,
        Watch,
        Problem
    }

    public sealed record FishingCheckupAnswer(string Status, string Answer, string? Suggestion)
    {
        public static FishingCheckupAnswer Create(FishingCheckupStatus status, string answer, string? suggestion = null) =>
            new(status.ToString(), answer, suggestion);
    }

    public sealed record FishingGroupGold(string Group, int Players, double EarnedPerStream, double RepairsPerStream, double AccidentsPerStream, double NetPerStream);

    /// <param name="WeeksToNext">Typical wait for players who are still saving. Null when nobody is, or when they can't earn it.</param>
    public sealed record FishingGroupUpgrade(string Group, int Players, int CanBuyNow, int Saving, int CannotEarn, int OwnsEverything, double? WeeksToNext);

    public sealed record FishingBoardWeek(DateTime From, int WeightRecords, int ValuableCatches, int GoldMoves)
    {
        public int Total => WeightRecords + ValuableCatches + GoldMoves;
    }

    /// <param name="Casts">Casts that landed a fish since lucky casts were recorded.</param>
    public sealed record FishingLuckyCasts(int Casts, int DoubleCatches, int Predators, double ExtraCatchChance, double PredatorChance);

    public sealed record FishingCheckup(
        int HistoryDays,
        int Streams,
        int Players,
        FishingCheckupAnswer Gold,
        List<FishingGroupGold> GoldByGroup,
        FishingCheckupAnswer Upgrades,
        List<FishingGroupUpgrade> UpgradesByGroup,
        FishingCheckupAnswer Boards,
        List<FishingBoardWeek> BoardWeeks,
        FishingLuckyCasts LuckyCasts);
}
