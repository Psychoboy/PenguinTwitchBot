using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class SetVariableHandler() : SyncSubActionHandlerBase<SetVariableType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.SetVariable;

        protected override SubActionResult ExecuteTyped(SetVariableType setVariableType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            setVariableType.Value = VariableReplacer.ReplaceVariables(setVariableType.Value, variables);
            variables[$"{setVariableType.Text}"] = setVariableType.Value;

            return SubActionResult.Completed();
        }
    }
}
