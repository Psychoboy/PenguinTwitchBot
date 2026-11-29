using PenguinTwitchBot.Application.ChatMessage.Notification;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ReplyToMessageHandler(ITwitchChatBot chatBot, Application.Notifications.IPenguinDispatcher dispatcher, ITwitchService twitchService) : SubActionHandlerBase<ReplyToMessageType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ReplyToMessage;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ReplyToMessageType replyToMessage, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context = null, int subActionIndex = -1)
        {
            replyToMessage.Text = VariableReplacer.ReplaceVariables(replyToMessage.Text, variables);

            if (variables.TryGetValue("OriginalEventArgs", out var originalEventArgs) && JsonUtils.DeserializeJson(originalEventArgs, out ChatMessageEventArgs? eventArgs) && eventArgs != null 
                && !string.IsNullOrWhiteSpace(eventArgs.MessageId))
            {
                await chatBot.ReplyToMessage(eventArgs.Name, eventArgs.MessageId, replyToMessage.Text, replyToMessage.StreamOnly);
            }
            else if (replyToMessage.UseBot)
            {
                await dispatcher.Publish(new SendBotMessage(replyToMessage.Text, replyToMessage.StreamOnly));
            }
            else
            {
                await twitchService.SendMesssageAsStreamer(replyToMessage.Text);
            }

            return SubActionResult.Completed();
        }
    }
}
