namespace PenguinTwitchBot.Bot.Overlay.TwitchVotes;

/// <summary>The fake event behind "Test on stream": uneven votes, lead changes and two updates close together.</summary>
internal static class TwitchVoteTest
{
    private const double Length = 20;

    private static readonly (double At, long[] Counts)[] PollSteps =
    [
        (0, [0, 0, 0]), (1.5, [3, 1, 0]), (3, [5, 9, 2]), (3.3, [6, 14, 2]), (6, [22, 17, 5]), (8.5, [25, 31, 21]),
        (11, [39, 34, 28]), (13.5, [44, 52, 30]), (16, [58, 61, 37]), (18, [74, 66, 41]), (Length, [81, 68, 43])
    ];

    private static readonly (double At, long[] Counts)[] PredictionSteps =
    [
        (0, [0, 0]), (1.5, [1200, 500]), (3, [2500, 6400]), (3.3, [2900, 9100]), (6, [15200, 10800]),
        (8.5, [18400, 27500]), (11, [41000, 30100]), (13.5, [52300, 48800])
    ];

    private const double PredictionLocksAt = 15;

    private static readonly string[] PollTitles = ["Ice fishing", "Sledding", "Snowball fight", "Build an igloo", "Nap time"];
    private static readonly string[] PredictionTitles = ["Yes", "No", "First try", "Second try", "Third try", "Fourth try", "Fifth try", "Sixth try", "Seventh try", "Never"];

    public static IReadOnlyList<(TimeSpan Delay, TwitchVote Vote)> Create(TwitchVoteKind kind, DateTimeOffset now, int? optionCount = null)
    {
        var isPoll = kind == TwitchVoteKind.Poll;
        var titles = isPoll ? PollTitles : PredictionTitles;
        var options = Math.Clamp(optionCount ?? (isPoll ? 3 : 2), 2, titles.Length);
        var id = $"test-{Guid.NewGuid():N}";
        var steps = (isPoll ? PollSteps : PredictionSteps).Select(s => (s.At, Vote: Build(s.Counts, TwitchVoteState.Active))).ToList();

        if (isPoll)
        {
            steps[^1] = (Length, Build(PollSteps[^1].Counts, TwitchVoteState.Ended) with { Status = TwitchVote.Completed });
        }
        else
        {
            var final = PredictionSteps[^1].Counts;
            steps.Add((PredictionLocksAt, Build(final, TwitchVoteState.Locked)));
            steps.Add((Length, Build(final, TwitchVoteState.Ended) with { Status = TwitchVote.Resolved, WinningOptionId = "1" }));
        }

        return steps.Select((s, i) => (TimeSpan.FromSeconds(s.At - (i == 0 ? 0 : steps[i - 1].At)), s.Vote)).ToList();

        TwitchVote Build(long[] counts, TwitchVoteState state) => new()
        {
            Kind = kind,
            Id = id,
            Title = isPoll ? "What should the penguins do next?" : "Will we beat this level?",
            Options = Enumerable.Range(0, options).Select(i =>
            {
                // Options past the scripted ones trail behind the first.
                var count = i < counts.Length ? counts[i] : counts[0] / (i + 1);
                // Twitch colors two outcomes blue and pink, and makes them all blue when there are more.
                var color = isPoll ? "" : options == 2 && i == 1 ? "pink" : "blue";
                return new TwitchVoteOption((i + 1).ToString(), titles[i], color, count, count == 0 || isPoll ? 0 : count / 450 + 1);
            }).ToList(),
            State = state,
            StartedAt = now,
            ClosesAt = now.AddSeconds(isPoll ? Length : PredictionLocksAt),
            IsTest = true
        };
    }
}
