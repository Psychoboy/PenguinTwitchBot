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
        foreach (var emote in await ChatEmoteExtractor.ExtractAsync(e.Fragments, emoteService))
        {
            tracker.Record(UsageCategories.Emote, emote.Name, e.UserId);
            tracker.RecordEmoteImage(emote.Name, emote.Url);
        }
    }
}
