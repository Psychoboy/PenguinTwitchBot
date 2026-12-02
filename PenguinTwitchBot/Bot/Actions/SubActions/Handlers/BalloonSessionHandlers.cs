using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Balloon;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class BalloonStartSessionHandler(
        IBalloonAscentService balloonAscentService,
        IGamePacingService? gamePacingService = null) : SubActionHandlerBase<BalloonStartSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.BalloonStartSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(BalloonStartSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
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
                var (allowed, reason) = await gamePacingService.CanStartTimedGameAsync("Balloon", triggeredBy);
                if (!allowed)
                {
                    context?.LogMessage(subActionIndex, $"Skipped Balloon session: {reason}");
                    return SubActionResult.Completed();
                }
            }

            context?.LogMessage(subActionIndex, $"Starting Balloon session for {durationSeconds?.ToString() ?? "default"}s");
            await balloonAscentService.StartSessionAsync(durationSeconds, resolvedTheme, triggeredBy);
            return SubActionResult.Completed();
        }
    }

    public class BalloonStopSessionHandler(IBalloonAscentService balloonAscentService) : SubActionHandlerBase<BalloonStopSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.BalloonStopSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(BalloonStopSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";
            context?.LogMessage(subActionIndex, "Stopping Balloon session");
            if (sessionSubAction.ClearQueue)
            {
                await balloonAscentService.ClearSessionQueueAsync();
            }
            await balloonAscentService.StopSessionAsync(triggeredBy);
            return SubActionResult.Completed();
        }
    }
}

