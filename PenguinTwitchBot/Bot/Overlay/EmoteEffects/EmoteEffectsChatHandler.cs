using PenguinTwitchBot.Application.ChatMessage.Notifications;

namespace PenguinTwitchBot.Bot.Overlay.EmoteEffects;

public sealed class EmoteEffectsChatHandler(IEmoteEffectsService emoteEffects) : Application.Notifications.INotificationHandler<ReceivedChatMessage>
{
    public Task Handle(ReceivedChatMessage notification, CancellationToken cancellationToken) =>
        emoteEffects.HandleChatAsync(notification.EventArgs);
}
