using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    internal static class BotChatSender
    {
        public static async Task SendAsBotAsync(ITwitchChatBot chatBot, ITwitchService twitchService, ChatType chat, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var result = await chatBot.SendMessage(text, chat.StreamOnly);
            if (result?.IsSent == true || !chat.FallBack) return;
            await twitchService.SendMesssageAsStreamer(text);
        }
    }
}
