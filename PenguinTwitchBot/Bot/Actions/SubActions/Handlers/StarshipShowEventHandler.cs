using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers;

public sealed class StarshipShowEventHandler(IStarshipExpeditionService starshipService) : SubActionHandlerBase<StarshipShowEventType>
{
    public override SubActionTypes SupportedType => SubActionTypes.StarshipShowEvent;

    protected override async Task<SubActionResult> ExecuteTypedAsync(StarshipShowEventType showSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
    {

        var resolved = VariableReplacer.ReplaceVariables(showSubAction.DurationSeconds ?? string.Empty, variables).Trim();
        if (!int.TryParse(resolved, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) || seconds < 1)
            return SubActionResult.Failure(showSubAction, $"Show duration '{resolved}' must be a whole number of seconds (1-3600).");

        var shown = await starshipService.ShowEventWidgetAsync(seconds);
        context?.LogMessage(subActionIndex, shown == null
            ? "No Starship Expedition event to show the event widget for"
            : $"Showing the Starship event widget for {Math.Clamp(seconds, 1, 3600)}s");
        return SubActionResult.Completed();
    }
}
