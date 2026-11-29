using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ParachuteRocketsHandler(IParachuteDropService parachuteDropService) : SubActionHandlerBase<ParachuteRocketsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ParachuteRockets;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ParachuteRocketsType rocketsSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var resolvedTarget = VariableReplacer.ReplaceVariables(rocketsSubAction.TargetUser ?? "", variables).Trim();
            if (resolvedTarget.Equals("%Args%", StringComparison.OrdinalIgnoreCase) ||
                resolvedTarget.Equals("{Target}", StringComparison.OrdinalIgnoreCase))
            {
                resolvedTarget = variables.TryGetValue("Target", out var t) ? t : "";
            }

            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "SubAction";

            CrashLandingScoreMode? scoreMode = null;
            if (Enum.TryParse<CrashLandingScoreMode>(rocketsSubAction.CrashLandingScoreMode, true, out var parsedMode))
            {
                scoreMode = parsedMode;
            }

            context?.LogMessage(
                subActionIndex,
                $"Launching {rocketsSubAction.Count} Sky Rockets (Pattern={rocketsSubAction.Pattern}, Target={resolvedTarget}, KillChance={rocketsSubAction.CanopyKillChance}%)");

            await parachuteDropService.FireRocketsAsync(new RocketFireRequest
            {
                Count = rocketsSubAction.Count,
                Pattern = rocketsSubAction.Pattern,
                TargetUser = string.IsNullOrWhiteSpace(resolvedTarget) ? null : resolvedTarget,
                CanopyKillChance = rocketsSubAction.CanopyKillChance,
                KnockbackMultiplier = rocketsSubAction.KnockbackMultiplier,
                ScoreModeOverride = scoreMode,
                TriggeredByUser = triggeredBy
            });
            return SubActionResult.Completed();
        }
    }
}

