using PenguinTwitchBot.Extensions;
using PenguinTwitchBot.TwitchApi.Models.Clips;

namespace PenguinTwitchBot.Bot.Commands.Shoutout;

public static class ShoutoutClipSelector
{
    public static Clip? Select(IEnumerable<Clip> clips, ShoutoutSettings settings, DateTime utcNow)
    {
        // Twitch reports "60 second" clips as slightly longer than 60.
        var playable = clips.Where(x => x.Duration < settings.MaxClipSeconds + 0.1).ToList();

        if (settings.PreferredClipAgeDays > 0)
        {
            var cutoff = utcNow.AddDays(-settings.PreferredClipAgeDays);
            var recent = playable.Where(x => x.CreatedAt >= cutoff).ToList();
            if (recent.Count > 0) playable = recent;
        }

        return settings.ClipSelection == ShoutoutClipSelections.MostViewed
            ? playable.MaxBy(x => x.ViewCount)
            : playable.RandomElementOrDefault();
    }
}
