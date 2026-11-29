using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.TwitchServices;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class UptimeHandler(ITwitchService twitchService) : SubActionHandlerBase<UptimeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.Uptime;

        protected override async Task<SubActionResult> ExecuteTypedAsync(UptimeType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var streamTime = await twitchService.StreamStartedAt();
            if (streamTime == DateTime.MinValue)
            {
                variables["Uptime"] = "Offline";

            }
            else
            {
                var currentTime = DateTime.UtcNow;
                var totalTime = currentTime - streamTime;
                variables["Uptime"] = totalTime.ToString(@"hh\:mm\:ss");
            }
            return SubActionResult.Completed();
        }
    }
}

