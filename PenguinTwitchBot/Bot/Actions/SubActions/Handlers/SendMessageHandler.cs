using PenguinTwitchBot.Application.ChatMessage.Notification;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.TwitchServices;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class SendMessageHandler(Application.Notifications.IPenguinDispatcher dispatcher, ITwitchService twitchService) : SubActionHandlerBase<SendMessageType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.SendMessage;

        protected override async Task<SubActionResult> ExecuteTypedAsync(SendMessageType sendMessageType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context = null, int subActionIndex = -1)
        {
            sendMessageType.Text = VariableReplacer.ReplaceVariables(sendMessageType.Text, variables);
            if (sendMessageType.UseBot)
            {
                await dispatcher.Publish(new SendBotMessage(sendMessageType.Text, sendMessageType.StreamOnly));
            }
            else
            {
                await twitchService.SendMesssageAsStreamer(sendMessageType.Text);
            }

            return SubActionResult.Completed();
        }
    }
}
