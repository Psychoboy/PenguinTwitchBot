namespace PenguinTwitchBot.Bot.Commands.Games.Platform
{
    public static class PlatformEventTypes
    {
        public const string Shake = "shake";
        public const string FakeOut = "fakeout";
        public const string Standoff = "standoff";
        public const string Fall = "fall";
    }

    public sealed record PlatformTimelineEvent(int AtMs, string Type, IReadOnlyList<int> Pads, int DurationMs);

    public sealed record PlatformRoundPlan(
        int PadCount,
        IReadOnlyList<int> FallenPads,
        int? WinningPad,
        IReadOnlyList<PlatformTimelineEvent> Events,
        int TotalMs)
    {
        /// <summary>How many pads fell before this pad did. The surviving pad outlasted every fall.</summary>
        public int PadsOutlasted(int pad)
        {
            var index = FallenPads.ToList().IndexOf(pad);
            return index >= 0 ? index : FallenPads.Count;
        }
    }

    public static class PlatformRoundPlanner
    {
        public const int IntroMs = 1500;
        public const int StandoffMs = 2500;
        public const int SettleMs = 800;
        public const int ShakeMs = 2200;
        public const int PlainShakeMs = 900;
        public const int FakeOutMs = 1300;
        public const int FallMs = 1000;
        public const int FinalFallMs = 1600;

        /// <summary>Picks one of the emptiest pads at random. Pads are numbered from 1.</summary>
        public static int PickPad(IReadOnlyList<int> playersPerPad, Random random)
        {
            ArgumentNullException.ThrowIfNull(playersPerPad);
            ArgumentNullException.ThrowIfNull(random);
            var fewest = playersPerPad.Min();
            var emptiest = Enumerable.Range(0, playersPerPad.Count).Where(i => playersPerPad[i] == fewest).ToList();
            return emptiest[random.Next(emptiest.Count)] + 1;
        }

        /// <summary>
        /// Plans a round. The fall order is a plain shuffle, so every pad has the same chance to be last
        /// whatever the players chose. Falling stops early once nobody is left standing.
        /// Each step is a quiet gap of <paramref name="secondsBetweenFalls"/> after the last fall has finished,
        /// then the warnings (false alarm, shaking or the final standoff), then the fall.
        /// </summary>
        public static PlatformRoundPlan Plan(IReadOnlyList<int> playersPerPad, int secondsBetweenFalls, bool suspense, Random random)
        {
            ArgumentNullException.ThrowIfNull(playersPerPad);
            ArgumentNullException.ThrowIfNull(random);
            var padCount = playersPerPad.Count;
            var order = Enumerable.Range(1, padCount).OrderBy(_ => random.Next()).ToList();
            var gap = Math.Max(0, secondsBetweenFalls) * 1000;

            var standing = new HashSet<int>(order);
            var playersLeft = playersPerPad.Sum();
            var fallen = new List<int>();
            var events = new List<PlatformTimelineEvent>();
            var fakeOutSteps = PickFakeOutSteps(padCount - 1, suspense, random);
            var t = IntroMs;

            for (var step = 0; step < padCount - 1 && playersLeft > 0; step++)
            {
                var pad = order[step];
                var isFinal = standing.Count == 2;
                var others = standing.Where(p => p != pad).OrderBy(_ => random.Next()).ToList();

                t += gap;
                if (suspense && isFinal)
                {
                    events.Add(new(t, PlatformEventTypes.Standoff, [.. standing.Order()], ShakeMs + StandoffMs));
                    t += ShakeMs + StandoffMs;
                }
                else if (suspense)
                {
                    if (fakeOutSteps.Contains(step) && others.Count > 0)
                    {
                        events.Add(new(t, PlatformEventTypes.FakeOut, [others[0]], FakeOutMs));
                        others.RemoveAt(0);
                        t += FakeOutMs + 300;
                    }

                    var decoys = others.Take(Math.Min(others.Count, standing.Count > 3 ? 2 : 1));
                    events.Add(new(t, PlatformEventTypes.Shake, [.. decoys.Append(pad).Order()], ShakeMs));
                    t += ShakeMs;
                }
                else
                {
                    events.Add(new(t, PlatformEventTypes.Shake, [pad], PlainShakeMs));
                    t += PlainShakeMs;
                }

                var fallMs = isFinal && suspense ? FinalFallMs : FallMs;
                events.Add(new(t, PlatformEventTypes.Fall, [pad], fallMs));
                t += fallMs;
                standing.Remove(pad);
                fallen.Add(pad);
                playersLeft -= playersPerPad[pad - 1];
            }

            int? winningPad = standing.Count == 1 && playersPerPad[standing.First() - 1] > 0 ? standing.First() : null;
            return new PlatformRoundPlan(padCount, fallen, winningPad, events, t + SettleMs);
        }

        private static HashSet<int> PickFakeOutSteps(int steps, bool suspense, Random random)
        {
            var nonFinal = steps - 1;
            if (!suspense || nonFinal < 1) return [];
            var count = nonFinal >= 4 ? 2 : 1;
            return [.. Enumerable.Range(0, nonFinal).OrderBy(_ => random.Next()).Take(count)];
        }
    }
}
