namespace PenguinTwitchBot.Bot.Overlay.EmoteEffects;

public sealed record EmoteComboUpdate(EmoteImage Emote, int Count, bool Started, EmoteComboLevel? Level);

/// <summary>
/// Tracks streaks of the same emote: each use within the window of the previous one extends the streak.
/// </summary>
public sealed class EmoteComboTracker(TimeProvider clock)
{
    private sealed class Streak
    {
        public int Count;
        public DateTimeOffset LastSeen;
    }

    private readonly Dictionary<string, Streak> _streaks = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    public List<EmoteComboUpdate> Record(IEnumerable<EmoteImage> emotesInMessage, EmoteComboSettings settings)
    {
        var updates = new List<EmoteComboUpdate>();
        if (!settings.Enabled) return updates;
        var now = clock.GetUtcNow();
        var window = TimeSpan.FromSeconds(settings.WindowSeconds);

        lock (_lock)
        {
            foreach (var stale in _streaks.Where(pair => now - pair.Value.LastSeen > window).Select(pair => pair.Key).ToList())
                _streaks.Remove(stale);

            foreach (var emote in emotesInMessage.DistinctBy(emote => emote.Name))
            {
                if (!_streaks.TryGetValue(emote.Name, out var streak))
                    _streaks[emote.Name] = streak = new Streak();
                streak.Count++;
                streak.LastSeen = now;
                if (streak.Count < settings.Threshold) continue;

                var level = settings.Levels.FirstOrDefault(candidate => candidate.Count == streak.Count);
                updates.Add(new EmoteComboUpdate(emote, streak.Count, streak.Count == settings.Threshold, level));
            }
        }
        return updates;
    }

    public void Reset()
    {
        lock (_lock) _streaks.Clear();
    }
}
