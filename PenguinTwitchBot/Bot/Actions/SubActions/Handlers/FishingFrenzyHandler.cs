using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class FishingFrenzyHandler(IFishingFrenzyService frenzyService) : SubActionHandlerBase<FishingFrenzyType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.FishingFrenzy;

        protected override async Task<SubActionResult> ExecuteTypedAsync(FishingFrenzyType frenzyAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.Equals(frenzyAction.Mode, "Stop", StringComparison.OrdinalIgnoreCase))
            {
                await frenzyService.StopFrenzyAsync(frenzyAction.AnnounceInChat);
                variables["fishing_frenzy_active"] = "false";
                return SubActionResult.Completed();
            }

            var resolvedName = VariableReplacer.ReplaceVariables(frenzyAction.FrenzyName, variables);
            var resolvedCategory = VariableReplacer.ReplaceVariables(frenzyAction.TargetCategory, variables);

            var state = await frenzyService.StartFrenzyAsync(
                string.IsNullOrWhiteSpace(resolvedName) ? "Fishing Frenzy" : resolvedName,
                frenzyAction.DurationMinutes,
                frenzyAction.RarityMultiplier,
                string.IsNullOrWhiteSpace(resolvedCategory) ? null : resolvedCategory,
                frenzyAction.CategoryBoost,
                frenzyAction.AnnounceInChat);

            variables["fishing_frenzy_active"] = "true";
            variables["fishing_frenzy_name"] = state.Name;
            variables["fishing_frenzy_ends_utc"] = state.EndsAtUtc.ToString("O");
            return SubActionResult.Completed();
        }
    }
}
