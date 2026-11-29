using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers;

public sealed class StarshipStopExpeditionHandler(IStarshipExpeditionService starshipService) : SubActionHandlerBase<StarshipStopExpeditionType>
{
    public override SubActionTypes SupportedType => SubActionTypes.StarshipStopExpedition;

    protected override async Task<SubActionResult> ExecuteTypedAsync(StarshipStopExpeditionType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
    {

        var stoppedBy = variables.TryGetValue("User", out var user) && !string.IsNullOrWhiteSpace(user) ? user : "SubAction";
        var stopped = await starshipService.StopExpeditionAsync(stoppedBy);
        context?.LogMessage(subActionIndex, stopped == null
            ? "No active Starship Expedition to stop"
            : $"Stopped Starship Expedition for {stoppedBy}");
        return SubActionResult.Completed();
    }
}
