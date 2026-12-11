using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ReplyToMessageHandler(ITwitchChatBot chatBot, ITwitchService twitchService) : SubActionHandlerBase<ReplyToMessageType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ReplyToMessage;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ReplyToMessageType replyToMessage, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context = null, int subActionIndex = -1)
        {
            replyToMessage.Text = VariableReplacer.ReplaceVariables(replyToMessage.Text, variables);

            if (variables.TryGetValue("OriginalEventArgs", out var originalEventArgs) && JsonUtils.DeserializeJson(originalEventArgs, out ChatMessageEventArgs? eventArgs) && eventArgs != null 
                && !string.IsNullOrWhiteSpace(eventArgs.MessageId))
            {
                var replied = await chatBot.ReplyToMessage(eventArgs.Name, eventArgs.MessageId, replyToMessage.Text, replyToMessage.StreamOnly);
                if (!replied && replyToMessage.FallBack && !string.IsNullOrWhiteSpace(replyToMessage.Text))
                {
                    await twitchService.SendMesssageAsStreamer($"@{eventArgs.Name} {replyToMessage.Text}");
                }
            }
            else if (replyToMessage.UseBot)
            {
                await BotChatSender.SendAsBotAsync(chatBot, twitchService, replyToMessage, replyToMessage.Text);
            }
            else
            {
                await twitchService.SendMesssageAsStreamer(replyToMessage.Text);
            }

            return SubActionResult.Completed();
        }
    }
}
