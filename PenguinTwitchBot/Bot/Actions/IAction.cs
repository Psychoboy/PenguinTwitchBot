using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions
{
    public interface IAction
    {
        Task<ActionType> AddAction(ActionType action);
        Task EnqueueAction(ConcurrentDictionary<string, string> variables, ActionType action, Guid? parentLogId = null, int? parentSubActionIndex = null);
        Task<SubActionResult> RunAction(ConcurrentDictionary<string, string> variables, ActionType action, ActionExecutionContext? context = null);
    }
}