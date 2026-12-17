namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public static class FishingBoardActivity
    {
        private const int BoardSize = 10;
        private const int WeeksShown = 8;
        private const int WeeksCompared = 4;
        private const int QuietWeek = 5;

        /// <summary>Changes to the fishing boards in the last weeks that had catches, newest first.</summary>
        public static List<FishingBoardWeek> Calculate(
            IEnumerable<(string UserId, Guid FishTypeId, double Weight, int Gold, DateTime CaughtAt)> catches,
            DateTime now)
        {
            var heaviest = new Dictionary<Guid, double>();
            var mostValuable = new PriorityQueue<int, int>();
            var totals = new Dictionary<string, long>();
            var board = new List<string>();
            var weeks = new List<FishingBoardWeek>();

            foreach (var week in catches.OrderBy(x => x.CaughtAt).GroupBy(x => (int)Math.Floor((now - x.CaughtAt).TotalDays / 7)))
            {
                var records = 0;
                var valuable = 0;
                foreach (var caught in week)
                {
                    // Filling an empty board isn't a change, or every new season would start with a flood of them.
                    var hasRecord = heaviest.TryGetValue(caught.FishTypeId, out var best);
                    if (!hasRecord || caught.Weight > best)
                    {
                        heaviest[caught.FishTypeId] = caught.Weight;
                        if (hasRecord) records++;
                    }

                    if (mostValuable.Count < BoardSize)
                    {
                        mostValuable.Enqueue(caught.Gold, caught.Gold);
                    }
                    else if (caught.Gold > mostValuable.Peek())
                    {
                        mostValuable.DequeueEnqueue(caught.Gold, caught.Gold);
                        valuable++;
                    }

                    totals[caught.UserId] = totals.GetValueOrDefault(caught.UserId) + caught.Gold;
                }

                var newBoard = totals.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(BoardSize).Select(x => x.Key).ToList();
                var climbed = newBoard.Where((user, place) => board.IndexOf(user) is var before && (before < 0 ? board.Count == BoardSize : place < before)).Count();
                board = newBoard;
                weeks.Add(new FishingBoardWeek(now.AddDays(-7 * (week.Key + 1)), records, valuable, climbed));
            }

            weeks.Reverse();
            return weeks.Take(WeeksShown).ToList();
        }

        public static FishingCheckupAnswer Evaluate(IReadOnlyList<FishingBoardWeek> weeks)
        {
            if (weeks.Count < 2)
            {
                return FishingCheckupAnswer.Create(FishingCheckupStatus.Unknown, "There isn't enough history yet. This needs two weeks with catches.");
            }

            var recentWeeks = Math.Min(WeeksCompared, weeks.Count);
            var recent = weeks.Take(recentWeeks).Average(x => x.Total);
            if (recent == 0)
            {
                return FishingCheckupAnswer.Create(
                    FishingCheckupStatus.Problem,
                    $"No. Nothing on the boards changed in the last {recentWeeks} weeks with fishing.",
                    "Start a new season by resetting the user data, or add fish so there are new records to set.");
            }

            var earlier = weeks.Count >= WeeksCompared * 2 ? weeks.Skip(WeeksCompared).Average(x => x.Total) : 0;
            return recent < QuietWeek && recent < earlier / 2
                ? FishingCheckupAnswer.Create(
                    FishingCheckupStatus.Watch,
                    $"They're slowing down: about {recent:0.#} changes a week, down from {earlier:0.#}.",
                    "Run a tournament, which starts with an empty board, or add fish so there are new records to set.")
                : FishingCheckupAnswer.Create(FishingCheckupStatus.Good, $"Yes, with about {recent:0.#} changes a week.");
        }
    }
}
