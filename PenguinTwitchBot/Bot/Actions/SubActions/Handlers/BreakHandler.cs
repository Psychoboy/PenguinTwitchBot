using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class BreakHandler() : SyncSubActionHandlerBase<BreakType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.Break;

        protected override SubActionResult ExecuteTyped(BreakType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context = null, int subActionIndex = -1)
        {
            context?.LogMessage(subActionIndex, "BreakHandler: Executing BreakType sub-action, returning Break result to stop current action execution.");
            return SubActionResult.Break("Break sub-action executed");
        }
    }

}
