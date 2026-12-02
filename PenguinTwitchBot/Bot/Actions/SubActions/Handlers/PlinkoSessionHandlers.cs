using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Plinko;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class PlinkoStartSessionHandler(
        IPlinkoDropService plinkoDropService,
        IGamePacingService? gamePacingService = null) : SubActionHandlerBase<PlinkoStartSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.PlinkoStartSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(PlinkoStartSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            int? durationSeconds = null;
            var resolvedDuration = VariableReplacer.ReplaceVariables(sessionSubAction.DurationSeconds ?? "", variables).Trim();
            if (int.TryParse(resolvedDuration, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedDuration) && parsedDuration > 0)
            {
                durationSeconds = parsedDuration;
            }

            var resolvedTheme = VariableReplacer.ReplaceVariables(sessionSubAction.ThemeOverrideId ?? "", variables).Trim();
            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";

            if (gamePacingService != null)
            {
                var (allowed, reason) = await gamePacingService.CanStartTimedGameAsync("Plinko", triggeredBy);
                if (!allowed)
                {
                    context?.LogMessage(subActionIndex, $"Skipped Plinko session: {reason}");
                    return SubActionResult.Completed();
                }
            }

            context?.LogMessage(subActionIndex, $"Starting Plinko session for {durationSeconds?.ToString() ?? "default"}s");
            await plinkoDropService.StartSessionAsync(durationSeconds, resolvedTheme, triggeredBy);
            return SubActionResult.Completed();
        }
    }

    public class PlinkoStopSessionHandler(IPlinkoDropService plinkoDropService) : SubActionHandlerBase<PlinkoStopSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.PlinkoStopSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(PlinkoStopSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";
            context?.LogMessage(subActionIndex, "Stopping Plinko session");
            if (sessionSubAction.ClearQueue)
            {
                await plinkoDropService.ClearSessionQueueAsync();
            }
            await plinkoDropService.StopSessionAsync(triggeredBy);
            return SubActionResult.Completed();
        }
    }
}

