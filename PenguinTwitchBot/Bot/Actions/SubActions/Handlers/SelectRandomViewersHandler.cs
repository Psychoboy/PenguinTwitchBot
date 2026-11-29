using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class SelectRandomViewersHandler(
        IViewerFeature viewerFeature,
        IServiceBackbone serviceBackbone) : SyncSubActionHandlerBase<SelectRandomViewersType>
    {
        private const string VariablePrefix = "selected_viewer_";

        public override SubActionTypes SupportedType => SubActionTypes.SelectRandomViewers;

        protected override SubActionResult ExecuteTyped(SelectRandomViewersType selectRandomViewers, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var excludedViewers = VariableReplacer.ReplaceVariables(selectRandomViewers.ExcludedViewers, variables)
                .Split([',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var sourceViewers = selectRandomViewers.ActiveOnly
                ? viewerFeature.GetActiveViewers()
                : viewerFeature.GetCurrentViewers();

            var eligibleViewers = sourceViewers
                .Where(viewer => !string.IsNullOrWhiteSpace(viewer) &&
                                 !excludedViewers.Contains(viewer) &&
                                 !serviceBackbone.IsKnownBot(viewer))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (var index = eligibleViewers.Count - 1; index > 0; index--)
            {
                var swapIndex = Random.Shared.Next(index + 1);
                (eligibleViewers[index], eligibleViewers[swapIndex]) = (eligibleViewers[swapIndex], eligibleViewers[index]);
            }

            foreach (var key in variables.Keys.Where(key =>
                         key.StartsWith(VariablePrefix, StringComparison.OrdinalIgnoreCase) &&
                         int.TryParse(key[VariablePrefix.Length..], out _)))
            {
                variables.TryRemove(key, out _);
            }

            var selectedViewers = eligibleViewers.Take(selectRandomViewers.ViewerCount).ToList();
            for (var index = 0; index < selectedViewers.Count; index++)
            {
                variables[$"{VariablePrefix}{index + 1}"] = selectedViewers[index];
            }

            variables["selected_viewer_count"] = selectedViewers.Count.ToString();
            context?.LogMessage(subActionIndex, $"Selected {selectedViewers.Count} of {eligibleViewers.Count} eligible{(selectRandomViewers.ActiveOnly ? " active" : "")} viewers");

            return SubActionResult.Completed();
        }
    }
}