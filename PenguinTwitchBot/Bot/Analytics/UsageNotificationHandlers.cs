using PenguinTwitchBot.Application.ChatMessage.Notifications;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Analytics;

public sealed class UsageCommandHandler(IUsageTracker tracker) : Application.Notifications.INotificationHandler<RunCommandNotification>
{
    public Task Handle(RunCommandNotification notification, CancellationToken cancellationToken)
    {
        var e = notification.EventArgs;
        if (e != null && !string.IsNullOrWhiteSpace(e.Command))
        {
            tracker.Record(UsageCategories.Command, e.Command.ToLowerInvariant(), e.UserId);
        }
        return Task.CompletedTask;
    }
}

public sealed class UsageEmoteHandler(IUsageTracker tracker, IUsageAnalyticsSettingsService settings, IEmoteService emoteService) : Application.Notifications.INotificationHandler<ReceivedChatMessage>
{
    public async Task Handle(ReceivedChatMessage notification, CancellationToken cancellationToken)
    {
        if (!settings.Current.Emotes) return;
        var e = notification.EventArgs;
        Dictionary<string, string>? knownEmotes = null;
        HashSet<string>? exactNames = null;

        foreach (var fragment in e.Fragments)
        {
            if (fragment.Type == "emote")
            {
                tracker.Record(UsageCategories.Emote, fragment.Text, e.UserId);
                tracker.RecordEmoteImage(fragment.Text, fragment.EmoteUrl);
                continue;
            }
            if (fragment.Type != "text" || string.IsNullOrWhiteSpace(fragment.Text)) continue;

            knownEmotes ??= await emoteService.GetEmotesAsync();
            foreach (var word in fragment.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!knownEmotes.TryGetValue(word, out var url)) continue;
                exactNames ??= new HashSet<string>(knownEmotes.Keys, StringComparer.Ordinal);
                if (exactNames.Contains(word))
                {
                    tracker.Record(UsageCategories.Emote, word, e.UserId);
                    tracker.RecordEmoteImage(word, url);
                }
            }
        }
    }
}
