namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public static class FishingPlayerGroups
    {
        public const string Casual = "Casual";
        public const string Regular = "Regular";
        public const string Heavy = "Heavy";
        public static readonly string[] All = [Casual, Regular, Heavy];
    }

    public sealed record FishingPlayerHabits(string Group, double CastsPerStream, double AttendancePercent, double CastsPerWeek);

    public sealed record FishingHabits(
        DateTime From,
        DateTime To,
        int Streams,
        double StreamsPerWeek,
        int Players,
        double? BonusTimePercent,
        List<FishingPlayerHabits> Groups)
    {
        private const int MinimumRecordedCatches = 200;

        public double CastsPerWeek(string group) => Groups.First(x => x.Group == group).CastsPerWeek;

        public static FishingHabits CreateDefault(DateTime now)
        {
            const double streamsPerWeek = 3;
            return new FishingHabits(now, now, 0, streamsPerWeek, 0, null,
            [
                new(FishingPlayerGroups.Casual, 15, 100, 15 * streamsPerWeek),
                new(FishingPlayerGroups.Regular, 30, 100, 30 * streamsPerWeek),
                new(FishingPlayerGroups.Heavy, 100, 100, 100 * streamsPerWeek)
            ]);
        }

        /// <param name="bonusActive">For each catch that recorded it, whether a frenzy or Boost Mode was active.</param>
        public static FishingHabits? Calculate(
            IEnumerable<(string UserId, DateTime Timestamp)> casts,
            IReadOnlyCollection<bool> bonusActive,
            DateTime now)
        {
            var activity = FishingActivity.Create(casts, now);
            if (activity == null) return null;

            var groups = activity.Groups.Select(group =>
            {
                var typicalCasts = FishingActivity.Median(group.Players.Select(x => (double)x.Casts));
                var typicalStreams = FishingActivity.Median(group.Players.Select(x => (double)x.Streams));
                return new FishingPlayerHabits(
                    group.Name,
                    typicalCasts / typicalStreams,
                    typicalStreams / activity.Streams * 100.0,
                    typicalCasts / activity.Weeks);
            }).ToList();

            double? bonusPercent = bonusActive.Count >= MinimumRecordedCatches
                ? bonusActive.Count(x => x) * 100.0 / bonusActive.Count
                : null;

            return new FishingHabits(activity.From, now, activity.Streams, activity.Streams / activity.Weeks, activity.PlayerCount, bonusPercent, groups);
        }
    }
}
