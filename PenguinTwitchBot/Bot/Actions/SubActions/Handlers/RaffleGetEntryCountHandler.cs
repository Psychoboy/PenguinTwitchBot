using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleGetEntryCountHandler(IRaffleRuntimeService raffleRuntimeService) : SubActionHandlerBase<RaffleGetEntryCountType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleGetEntryCount;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleGetEntryCountType raffleGetEntryCount, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var raffleKey = VariableReplacer.ReplaceVariables(raffleGetEntryCount.RaffleKey, variables);
            var result = await raffleRuntimeService.GetEntryCountAsync(raffleKey);
            if (result.Status == "not_running" &&
                variables.TryGetValue("raffle_success", out var previousSuccess) &&
                previousSuccess == "true")
            {
                variables["raffle_is_active"] = "false";
                return SubActionResult.Completed();
            }

            RaffleSubActionVariableWriter.Write(variables, result);
            return SubActionResult.Completed();
        }
    }
}