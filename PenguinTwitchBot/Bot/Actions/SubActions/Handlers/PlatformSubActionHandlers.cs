using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Platform;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class PlatformJoinHandler(IPlatformRouletteService platformRouletteService, IViewerFeature? viewerFeature = null) : SubActionHandlerBase<PlatformJoinType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.PlatformJoin;

        protected override async Task<SubActionResult> ExecuteTypedAsync(PlatformJoinType joinSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            var resolvedUser = VariableReplacer.ReplaceVariables(joinSubAction.Username ?? "%User%", variables).Trim();
            if (string.IsNullOrWhiteSpace(resolvedUser) || resolvedUser.Equals("%User%", StringComparison.OrdinalIgnoreCase))
            {
                resolvedUser = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "Viewer";
            }

            var input = VariableReplacer.ReplaceVariables(joinSubAction.Input ?? "", variables).Trim();
            if (input.Equals("%Args%", StringComparison.OrdinalIgnoreCase))
            {
                input = "";
            }

            var eventArgs = CommandEventArgsConverter.FromDictionaryOrNull(variables) ?? new CommandEventArgs
            {
                Name = resolvedUser.ToLowerInvariant(),
                DisplayName = resolvedUser,
                Arg = input,
                FromOwnChannel = true
            };

            var userChanged = !string.Equals(eventArgs.DisplayName, resolvedUser, StringComparison.OrdinalIgnoreCase) &&
                              !string.Equals(eventArgs.Name, resolvedUser, StringComparison.OrdinalIgnoreCase);
            eventArgs.DisplayName = resolvedUser;
            eventArgs.Name = resolvedUser.ToLowerInvariant();
            eventArgs.Command = PlatformRouletteService.CommandName;
            if (userChanged)
            {
                eventArgs.UserId = string.Empty;
            }
            await DropGameUserKey.ResolveViewerIdentityAsync(viewerFeature, eventArgs);

            context?.LogMessage(subActionIndex, $"Joining Platforms Roulette for {resolvedUser}");
            await platformRouletteService.JoinAsync(eventArgs, input);
            return SubActionResult.Completed();
        }
    }

    public class PlatformStartSessionHandler(
        IPlatformRouletteService platformRouletteService,
        IGamePacingService? gamePacingService = null) : SubActionHandlerBase<PlatformStartSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.PlatformStartSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(PlatformStartSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            int? durationSeconds = null;
            var resolvedDuration = VariableReplacer.ReplaceVariables(sessionSubAction.DurationSeconds ?? "", variables).Trim();
            if (int.TryParse(resolvedDuration, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
            {
                durationSeconds = parsed;
            }

            var resolvedTheme = VariableReplacer.ReplaceVariables(sessionSubAction.ThemeOverrideId ?? "", variables).Trim();
            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";

            if (await GamePacingGate.TryGateSubActionAsync(gamePacingService, "Platforms Roulette", triggeredBy, context, subActionIndex) is { } blocked)
            {
                return blocked;
            }

            context?.LogMessage(subActionIndex, $"Starting Platforms Roulette for {durationSeconds?.ToString(CultureInfo.InvariantCulture) ?? "default"}s");
            await platformRouletteService.StartSessionAsync(durationSeconds, resolvedTheme, triggeredBy);
            return SubActionResult.Completed();
        }
    }

    public class PlatformStopSessionHandler(IPlatformRouletteService platformRouletteService) : SubActionHandlerBase<PlatformStopSessionType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.PlatformStopSession;

        protected override async Task<SubActionResult> ExecuteTypedAsync(PlatformStopSessionType sessionSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";
            context?.LogMessage(subActionIndex, "Stopping Platforms Roulette");
            if (sessionSubAction.ClearQueue)
            {
                await platformRouletteService.ClearSessionQueueAsync();
            }
            await platformRouletteService.StopSessionAsync(triggeredBy);
            return SubActionResult.Completed();
        }
    }
}
