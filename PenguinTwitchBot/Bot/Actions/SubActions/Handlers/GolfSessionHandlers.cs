using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Golf;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class GolfStartSessionHandler(
        IGolfGameService golfGameService,
        IGamePacingService? gamePacingService = null) : SubActionHandlerBase<GolfStartSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.GolfStartSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(GolfStartSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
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
                var (allowed, reason) = await gamePacingService.CanStartTimedGameAsync("Golf", triggeredBy);
                if (!allowed)
                {
                    context?.LogMessage(subActionIndex, $"Skipped Golf session: {reason}");
                    return SubActionResult.Completed();
                }
            }

            context?.LogMessage(subActionIndex, $"Starting Golf session for {durationSeconds?.ToString() ?? "default"}s");
            await golfGameService.StartSessionAsync(durationSeconds, resolvedTheme, triggeredBy);
            return SubActionResult.Completed();
        }
    }

    public class GolfStopSessionHandler(IGolfGameService golfGameService) : SubActionHandlerBase<GolfStopSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.GolfStopSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(GolfStopSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";
            context?.LogMessage(subActionIndex, "Stopping Golf session");
            if (sessionSubAction.ClearQueue)
            {
                await golfGameService.ClearSessionQueueAsync();
            }
            await golfGameService.StopSessionAsync(triggeredBy);
            return SubActionResult.Completed();
        }
    }
}

