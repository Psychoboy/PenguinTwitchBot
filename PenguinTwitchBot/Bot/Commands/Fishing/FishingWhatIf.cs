using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingOdds(
        double LineSnapChance,
        double RodSnapChance,
        double ReelJamChance,
        double TackleBoxLostChance,
        double NetBreakChance,
        double RepairCostMultiplier)
    {
        internal double SuccessChance =>
            (1 - LineSnapChance) * (1 - RodSnapChance) * (1 - ReelJamChance) * (1 - TackleBoxLostChance) * (1 - NetBreakChance);

        public static FishingOdds From(FishingSettings settings) => new(
            settings.LineSnapChance,
            settings.RodSnapChance,
            settings.ReelJamChance,
            settings.TackleBoxLostChance,
            settings.NetBreakChance,
            settings.RepairCostMultiplier);

        public FishingOdds Normalize() => new(
            Math.Clamp(LineSnapChance, 0, 1),
            Math.Clamp(RodSnapChance, 0, 1),
            Math.Clamp(ReelJamChance, 0, 1),
            Math.Clamp(TackleBoxLostChance, 0, 1),
            Math.Clamp(NetBreakChance, 0, 1),
            Math.Clamp(RepairCostMultiplier, 0, 10));
    }

    public readonly record struct FishingGoldPerCast(double Earned, double Repairs, double Accidents)
    {
        public double Net => Earned - Repairs - Accidents;
    }

    /// <param name="Set">The last completed set. 0 is a player without gear.</param>
    public sealed record FishingWhatIfSet(int Set, List<string> Items, double CurrentNet, FishingGoldPerCast Changed);

    /// <param name="CurrentWeeks">Null when every set can never be earned.</param>
    /// <param name="ChangedWeeks">Null when every set can never be earned.</param>
    public sealed record FishingWhatIfWeeks(string Group, double? CurrentWeeks, double? ChangedWeeks);

    public sealed record FishingWhatIf(FishingOdds Current, List<FishingWhatIfSet> Sets, List<FishingWhatIfWeeks> Weeks);
}
