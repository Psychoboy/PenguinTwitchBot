using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class SetGlobalVariableHandler(ILogger<SetGlobalVariableHandler> logger, IUnitOfWork unitOfWork) : SubActionHandlerBase<SetGlobalVariableType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.SetGlobalVariable;

        protected override async Task<SubActionResult> ExecuteTypedAsync(SetGlobalVariableType setGlobalVariableType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var variableName = setGlobalVariableType.Text?.Trim();
            if (string.IsNullOrWhiteSpace(variableName))
            {
                return SubActionResult.UserFacingFailure(setGlobalVariableType, "Global variable name is required.");
            }

            var value = VariableReplacer.ReplaceVariables(setGlobalVariableType.Value, variables);
            await unitOfWork.GlobalVariables.UpsertAsync(variableName, value);

            logger.LogInformation("Stored global variable {VariableName}", variableName);
            context?.LogMessage(subActionIndex, $"Stored global variable '{variableName}'.");
            return SubActionResult.Completed();
        }
    }
}