using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ResetCooldownsHandler(ICommandHandler commandHandler) : SubActionHandlerBase<ResetCooldownsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ResetCooldowns;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ResetCooldownsType resetCooldowns, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var commandName = VariableReplacer.ReplaceVariables(resetCooldowns.CommandName, variables);
            if (string.IsNullOrWhiteSpace(commandName) && variables.TryGetValue(ActionExecutionVariableKeys.CooldownCommandName, out var queuedCommandName))
            {
                commandName = queuedCommandName;
            }

            if (string.IsNullOrWhiteSpace(commandName))
            {
                return SubActionResult.Failure(resetCooldowns, "No command name provided for ResetCooldownsHandler");
            }

            var userName = VariableReplacer.ReplaceVariables(resetCooldowns.UserName, variables);
            if (string.IsNullOrWhiteSpace(userName) && variables.TryGetValue(ActionExecutionVariableKeys.CooldownUserName, out var queuedUserName))
            {
                userName = queuedUserName;
            }

            await commandHandler.ResetCooldownsForCommand(
                commandName,
                userName,
                resetCooldowns.ResetUserCooldown,
                resetCooldowns.ResetGlobalCooldown);

            context?.LogMessage(subActionIndex,
                $"Reset cooldowns for {commandName} (user: {resetCooldowns.ResetUserCooldown}, global: {resetCooldowns.ResetGlobalCooldown})");
            return SubActionResult.Completed();
        }
    }
}