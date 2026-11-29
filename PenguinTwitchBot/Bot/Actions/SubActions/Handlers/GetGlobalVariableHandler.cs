using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class GetGlobalVariableHandler(ILogger<GetGlobalVariableHandler> logger, IUnitOfWork unitOfWork) : SubActionHandlerBase<GetGlobalVariableType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.GetGlobalVariable;

        protected override async Task<SubActionResult> ExecuteTypedAsync(GetGlobalVariableType getGlobalVariableType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var variableName = getGlobalVariableType.Text?.Trim();
            var targetVariableName = getGlobalVariableType.TargetVariableName?.Trim();

            if (string.IsNullOrWhiteSpace(variableName))
            {
                return SubActionResult.UserFacingFailure(getGlobalVariableType, "Global variable name is required.");
            }

            if (string.IsNullOrWhiteSpace(targetVariableName))
            {
                return SubActionResult.UserFacingFailure(getGlobalVariableType, "Local variable name is required.");
            }

            var globalVariable = await unitOfWork.GlobalVariables.GetByNameAsync(variableName);
            var value = globalVariable?.Value ?? string.Empty;

            variables[targetVariableName] = value;

            if (globalVariable == null)
            {
                logger.LogInformation("Global variable {VariableName} was not found. Stored an empty value in local variable {TargetVariableName}.", variableName, targetVariableName);
                context?.LogMessage(subActionIndex, $"Global variable '{variableName}' was not found; '{targetVariableName}' was set to an empty value.");
            }
            else
            {
                logger.LogInformation("Loaded global variable {VariableName} into local variable {TargetVariableName}", variableName, targetVariableName);
                context?.LogMessage(subActionIndex, $"Loaded global variable '{variableName}' into '{targetVariableName}'.");
            }
            return SubActionResult.Completed();
        }
    }
}