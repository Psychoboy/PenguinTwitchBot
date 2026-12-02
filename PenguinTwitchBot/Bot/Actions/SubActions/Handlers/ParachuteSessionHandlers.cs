using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ParachuteStartSessionHandler(
        IParachuteDropService parachuteDropService,
        IGamePacingService? gamePacingService = null) : SubActionHandlerBase<ParachuteStartSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ParachuteStartSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ParachuteStartSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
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
                var (allowed, reason) = await gamePacingService.CanStartTimedGameAsync("Parachute", triggeredBy);
                if (!allowed)
                {
                    context?.LogMessage(subActionIndex, $"Skipped Parachute session: {reason}");
                    return SubActionResult.Completed();
                }
            }

            context?.LogMessage(subActionIndex, $"Starting Parachute session for {durationSeconds?.ToString() ?? "default"}s");
            await parachuteDropService.StartSessionAsync(durationSeconds, resolvedTheme, triggeredBy);
            return SubActionResult.Completed();
        }
    }

    public class ParachuteStopSessionHandler(IParachuteDropService parachuteDropService) : SubActionHandlerBase<ParachuteStopSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ParachuteStopSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ParachuteStopSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";
            context?.LogMessage(subActionIndex, "Stopping Parachute session");
            if (sessionSubAction.ClearQueue)
            {
                await parachuteDropService.ClearSessionQueueAsync();
            }
            await parachuteDropService.StopSessionAsync(triggeredBy);
            return SubActionResult.Completed();
        }
    }
}

