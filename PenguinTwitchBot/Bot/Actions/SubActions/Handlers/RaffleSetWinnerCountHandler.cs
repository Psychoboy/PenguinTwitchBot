using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleSetWinnerCountHandler(IRaffleRuntimeService raffleRuntimeService) : SubActionHandlerBase<RaffleSetWinnerCountType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleSetWinnerCount;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleSetWinnerCountType raffleSetWinnerCount, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var raffleKey = VariableReplacer.ReplaceVariables(raffleSetWinnerCount.RaffleKey, variables);
            var result = await raffleRuntimeService.SetWinnerCountAsync(raffleKey, raffleSetWinnerCount.WinnerCount);
            RaffleSubActionVariableWriter.Write(variables, result);
            return SubActionResult.Completed();
        }
    }
}