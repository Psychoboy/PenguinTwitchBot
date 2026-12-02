using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RaffleStartHandler(
        IRaffleRuntimeService raffleRuntimeService,
        IGamePacingService? gamePacingService = null) : SubActionHandlerBase<RaffleStartType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RaffleStart;

        protected override async Task<SubActionResult> ExecuteTypedAsync(RaffleStartType raffleStart, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            var raffleKey = VariableReplacer.ReplaceVariables(raffleStart.RaffleKey, variables);
            var raffleName = VariableReplacer.ReplaceVariables(raffleStart.RaffleName, variables);
            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";

            if (gamePacingService != null)
            {
                var (allowed, reason) = await gamePacingService.CanStartTimedGameAsync(
                    string.IsNullOrWhiteSpace(raffleName) ? $"Raffle ({raffleKey})" : raffleName,
                    triggeredBy);
                if (!allowed)
                {
                    context?.LogMessage(subActionIndex, $"Skipped raffle '{raffleName}': {reason}");
                    return SubActionResult.Completed();
                }
            }

            var totalAwardText = VariableReplacer.ReplaceVariables(raffleStart.TotalAward, variables);
            if (!long.TryParse(totalAwardText, out var totalAward) || totalAward < 0)
            {
                return SubActionResult.Failure(raffleStart, "Invalid Total Award value for RaffleStart: {TotalAward}", totalAwardText);
            }

            var result = await raffleRuntimeService.StartAsync(new RaffleStartRequest
            {
                RaffleKey = raffleKey,
                RaffleName = raffleName,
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