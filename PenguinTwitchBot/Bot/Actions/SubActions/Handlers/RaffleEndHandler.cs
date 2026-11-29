using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleEndHandler(IRaffleRuntimeService raffleRuntimeService) : SubActionHandlerBase<RaffleEndType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleEnd;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleEndType raffleEnd, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var raffleKey = VariableReplacer.ReplaceVariables(raffleEnd.RaffleKey, variables);
            var result = await raffleRuntimeService.EndAsync(raffleKey);
            RaffleSubActionVariableWriter.Write(variables, result);
            return SubActionResult.Completed();
        }
    }
}