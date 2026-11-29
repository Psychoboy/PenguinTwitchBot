using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Parachute;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ParachuteDropletsHandler(IParachuteDropService parachuteDropService) : SubActionHandlerBase<ParachuteDropletsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.ParachuteDroplets;

        protected override async Task<SubActionResult> ExecuteTypedAsync(ParachuteDropletsType dropletsSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var resolvedEmote = VariableReplacer.ReplaceVariables(dropletsSubAction.EmoteOrImage ?? "", variables).Trim();
            if (resolvedEmote.Equals("%Args%", StringComparison.OrdinalIgnoreCase))
            {
                resolvedEmote = "";
            }

            var triggeredBy = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "Action";
            var eventArgs = CommandEventArgsConverter.FromDictionaryOrNull(variables);

            context?.LogMessage(
                subActionIndex,
                $"Spawning {dropletsSubAction.Count} Parachute Droplets (Size={dropletsSubAction.SizePreset}, Speed={dropletsSubAction.SpeedPreset}, Pattern={dropletsSubAction.SpawnPattern})");

            await parachuteDropService.SpawnDropletsAsync(new DropletSpawnRequest
            {
                Count = dropletsSubAction.Count,
                SizePreset = dropletsSubAction.SizePreset,
                SpeedPreset = dropletsSubAction.SpeedPreset,
                SpawnPattern = dropletsSubAction.SpawnPattern,
                KnockbackMultiplier = dropletsSubAction.KnockbackMultiplier,
                EmoteOrImage = resolvedEmote,
                NativeEmoteUrl = eventArgs?.EmoteUrl,
                Fragments = eventArgs?.Fragments,
                AllowDirectUrlOrPath = true,
                TriggeredByUser = triggeredBy
            });
            return SubActionResult.Completed();
        }
    }
}
