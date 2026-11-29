using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class StarshipShowStatusHandler(IStarshipExpeditionService starshipService) : SubActionHandlerBase<StarshipShowStatusType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.StarshipShowStatus;

        protected override async Task<SubActionResult> ExecuteTypedAsync(StarshipShowStatusType showSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var resolved = VariableReplacer.ReplaceVariables(showSubAction.DurationSeconds ?? "", variables).Trim();
            if (!int.TryParse(resolved, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) || seconds < 1)
            {
                return SubActionResult.Failure(showSubAction, $"Show duration '{resolved}' must be a whole number of seconds (1-3600).");
            }

            var shown = await starshipService.ShowStatusWidgetAsync(seconds);
            context?.LogMessage(subActionIndex, shown == null
                ? "No Starship Expedition to show the status widget for"
                : $"Showing the Starship status widget for {Math.Clamp(seconds, 1, 3600)}s");
            return SubActionResult.Completed();
        }
    }
}
