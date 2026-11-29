using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class CurrentTimeHandler() : SyncSubActionHandlerBase<CurrentTimeType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.CurrentTime;

        protected override SubActionResult ExecuteTyped(CurrentTimeType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            var time = DateTime.Now.ToString("h:mm:ss tt");
            variables["current_time"] = time;
            return SubActionResult.Completed();
        }
    }
}
