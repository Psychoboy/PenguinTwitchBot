using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleStartHandler(IRaffleRuntimeService raffleRuntimeService) : SubActionHandlerBase<RaffleStartType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleStart;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleStartType raffleStart, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var totalAwardText = VariableReplacer.ReplaceVariables(raffleStart.TotalAward, variables);
            if (!long.TryParse(totalAwardText, out var totalAward) || totalAward < 0)
            {
                return SubActionResult.Failure(raffleStart, "Invalid Total Award value for RaffleStart: {TotalAward}", totalAwardText);
            }

            var result = await raffleRuntimeService.StartAsync(new RaffleStartRequest
            {
                RaffleKey = VariableReplacer.ReplaceVariables(raffleStart.RaffleKey, variables),
                RaffleName = VariableReplacer.ReplaceVariables(raffleStart.RaffleName, variables),
                JoinCommand = VariableReplacer.ReplaceVariables(raffleStart.JoinCommand, variables),
                PointGameName = VariableReplacer.ReplaceVariables(raffleStart.PointGameName, variables),
                PointTypeId = raffleStart.PointTypeId,
                WinnerCount = raffleStart.WinnerCount,
                TotalAward = totalAward
            });

            RaffleSubActionVariableWriter.Write(variables, result);
            return SubActionResult.Completed();
        }
    }
}