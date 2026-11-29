using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleEnterHandler(IRaffleRuntimeService raffleRuntimeService) : SubActionHandlerBase<RaffleEnterType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleEnter;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleEnterType raffleEnter, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var raffleKey = VariableReplacer.ReplaceVariables(raffleEnter.RaffleKey, variables);
            var eventArgs = CommandEventArgsConverter.FromDictionaryOrNull(variables);
            var username = eventArgs?.Name ?? variables.GetValueOrDefault("Name") ?? string.Empty;

            if (string.IsNullOrWhiteSpace(username))
            {
                return SubActionResult.Failure(raffleEnter, "Raffle Enter requires a command user context.");
            }

            var result = await raffleRuntimeService.EnterAsync(raffleKey, username);
            RaffleSubActionVariableWriter.Write(variables, result);
            return SubActionResult.Completed();
        }
    }
}