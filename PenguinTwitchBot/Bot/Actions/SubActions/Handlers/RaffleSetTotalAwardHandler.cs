using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleSetTotalAwardHandler(IRaffleRuntimeService raffleRuntimeService) : SubActionHandlerBase<RaffleSetTotalAwardType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleSetTotalAward;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleSetTotalAwardType raffleSetTotalAward, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var raffleKey = VariableReplacer.ReplaceVariables(raffleSetTotalAward.RaffleKey, variables);
            var totalAwardText = VariableReplacer.ReplaceVariables(raffleSetTotalAward.TotalAward, variables);

            if (!long.TryParse(totalAwardText, out var totalAward) || totalAward < 0)
            {
                return SubActionResult.Failure(raffleSetTotalAward, "Invalid Total Award value for RaffleSetTotalAward: {TotalAward}", totalAwardText);
            }

            var result = await raffleRuntimeService.SetTotalAwardAsync(raffleKey, totalAward);
            RaffleSubActionVariableWriter.Write(variables, result);
            return SubActionResult.Completed();
        }
    }
}