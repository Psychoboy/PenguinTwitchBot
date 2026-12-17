namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingPlayerActivity(string UserId, int Casts, int Streams);

    public sealed record FishingPlayerGroup(string Name, List<FishingPlayerActivity> Players);

    /// <summary>Who fished in a period, split into three equal groups by how much they cast.</summary>
    public sealed record FishingActivity(DateTime From, double Weeks, int Streams, int PlayerCount, List<FishingPlayerGroup> Groups)
    {
        private const int MinimumCastsPerPlayer = 5;
        private const int MinimumStreamsPerPlayer = 2;
        private static readonly TimeSpan StreamGap = TimeSpan.FromHours(4);
        private static readonly TimeSpan LongestStream = TimeSpan.FromHours(24);

        public static FishingActivity? Create(IEnumerable<(string UserId, DateTime Timestamp)> casts, DateTime now)
        {
            var ordered = casts.OrderBy(x => x.Timestamp).ToList();
            if (ordered.Count == 0) return null;

            var streamNumbers = NumberStreams(ordered.Select(x => x.Timestamp));
            var everyone = ordered
                .Zip(streamNumbers, (cast, stream) => (cast.UserId, Stream: stream))
                .GroupBy(x => x.UserId)
                .Select(x => new FishingPlayerActivity(x.Key, x.Count(), x.Select(c => c.Stream).Distinct().Count()))
                .OrderBy(x => x.Casts)
                .ToList();
            var players = everyone.Where(x => x.Casts >= MinimumCastsPerPlayer && x.Streams >= MinimumStreamsPerPlayer).ToList();
            if (players.Count == 0) players = everyone;

            var groups = FishingPlayerGroups.All.Select((name, index) => new FishingPlayerGroup(
                name,
                players.Count < FishingPlayerGroups.All.Length
                    ? players
                    : players[(index * players.Count / 3)..((index + 1) * players.Count / 3)])).ToList();

            return new FishingActivity(
                ordered[0].Timestamp,
                Math.Max(1.0, (now - ordered[0].Timestamp).TotalDays / 7.0),
                streamNumbers[^1],
                players.Count,
                groups);
        }

        public static double Median(IEnumerable<double> values)
        {
            var sorted = values.Order().ToList();
            var middle = sorted.Count / 2;
            return sorted.Count % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
        }

        private static List<int> NumberStreams(IEnumerable<DateTime> orderedTimestamps)
        {
            var numbers = new List<int>();
            var started = DateTime.MinValue;
            var previous = DateTime.MinValue;
            var stream = 0;

            foreach (var timestamp in orderedTimestamps)
            {
                if (stream == 0 || timestamp - previous > StreamGap || timestamp - started > LongestStream)
                {
                    stream++;
                    started = timestamp;
                }

                previous = timestamp;
                numbers.Add(stream);
            }

            return numbers;
        }
    }
}
