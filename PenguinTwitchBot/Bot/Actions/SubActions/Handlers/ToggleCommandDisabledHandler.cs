using Microsoft.Extensions.Logging;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ToggleCommandDisabledHandler(IActionCommandService commandService, ILogger<ToggleCommandDisabledHandler> logger) : SubActionHandlerBase<ToggleCommandDisabledType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ToggleCommandDisabledState;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ToggleCommandDisabledType toggleCommandDisabled, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if(string.IsNullOrWhiteSpace(toggleCommandDisabled.CommandName))
            {
                return SubActionResult.Failure(toggleCommandDisabled, "No command name provided for ToggleCommandDisabledHandler");
            }

            var command = await commandService.GetByCommandNameAsync(toggleCommandDisabled.CommandName);
            if (command == null)
            {
                return SubActionResult.Failure(toggleCommandDisabled, "No command found with name '{CommandName}' for ToggleCommandDisabledHandler", toggleCommandDisabled.CommandName);
            }
            command.Disabled = toggleCommandDisabled.IsDisabled;
            await commandService.UpdateAsync(command);
            var state = toggleCommandDisabled.IsDisabled ? "disabled" : "enabled";
            context?.LogMessage(subActionIndex, $"Command {command.CommandName} (ID: {command.Id}) set to {state}");
            logger.LogInformation("Command {CommandName} (ID: {CommandId}) set to {State}", command.CommandName, command.Id, state);
            return SubActionResult.Completed();
        }
    }
}

