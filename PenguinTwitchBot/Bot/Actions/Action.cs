using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Extensions;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions
{
    public class Action(
        ILogger<Action> logger, 
        IServiceScopeFactory scopeFactory, 
        IServiceBackbone serviceBackbone) : IAction
    {
        public async Task<ActionType> AddAction(ActionType action)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.Actions.Add(action);
            db.SaveChanges();
            return action;
        }

        public async Task EnqueueAction(ConcurrentDictionary<string, string> variables, ActionType action, Guid? parentLogId = null, int? parentSubActionIndex = null)
        {
            if(action.OnlineOnly && !serviceBackbone.IsOnline)
            {
                logger.LogInformation("Action {ActionName} is set to only run when streamer is online, but streamer is currently offline, skipping", action.Name);
                return;
            }

            if(action.Enabled == false)
            {
                logger.LogInformation("Action {ActionName} is disabled, skipping", action.Name);
                return;
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var queueManager = scope.ServiceProvider.GetRequiredService<IQueueManager>();
            var queue = await queueManager.GetQueueAsync(action.QueueName);
            await queue.EnqueueAsync(action, variables, parentLogId, parentSubActionIndex);
            logger.LogDebug("Action {ActionName} enqueued to {QueueName}", action.Name, action.QueueName);
        }

        public async Task<SubActionResult> RunAction(ConcurrentDictionary<string, string> variables, ActionType action, ActionExecutionContext? context = null)
        {
            if (!action.Enabled)
            {
                logger.LogInformation("Action {action.Name} was disabled so skipping", action.Name);
                return SubActionResult.Completed();
            }

            var enabledSubActions = action.SubActions.Where(x => x.Enabled == true).ToList();

            if (action.RandomAction)
            {
                var bagKey = action.Id != Guid.Empty
                    ? $"action:{action.Id}"
                    : $"action:{action.Name}";

                var subAction = enabledSubActions.NextFromShuffleBag(bagKey, s => s.Id != Guid.Empty ? (object)s.Id : s);
                if (subAction != null)
                {
                    var result = await RunSubAction(subAction, subAction.Index, variables, context);
                    return NormalizeActionBoundaryResult(result);
                }
            }

            if (action.ConcurrentAction)
            {
                var subActions = enabledSubActions;
                var tasks = subActions.Select(item => RunSubAction(item, item.Index, variables, context));
                var results = await Task.WhenAll(tasks);
                return NormalizeActionBoundaryResult(AggregateConcurrentResults(results));
            }

            foreach (var subAction in enabledSubActions.OrderBy(subAction => subAction.Index))
            {
                var result = await RunSubAction(subAction, subAction.Index, variables, context);
                if (result.ShouldStopAction)
                {
                    return NormalizeActionBoundaryResult(result);
                }
            }

            return SubActionResult.Completed();
        }

        private static SubActionResult NormalizeActionBoundaryResult(SubActionResult result) =>
            result.IsBreak ? SubActionResult.Completed() : result;

        internal static SubActionResult AggregateConcurrentResults(IReadOnlyList<SubActionResult> results)
        {
            SubActionResult? failure = null;
            SubActionResult? breakResult = null;

            foreach (var result in results)
            {
                switch (result.Outcome)
                {
                    case SubActionOutcome.UserFacingFailure:
                        return result;
                    case SubActionOutcome.Failure:
                        failure ??= result;
                        break;
                    case SubActionOutcome.Break:
                        breakResult ??= result;
                        break;
                }
            }

            return failure ?? breakResult ?? SubActionResult.Completed();
        }

        private async Task<SubActionResult> RunSubAction(SubActionType subAction, int subActionIndex, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var factory = scope.ServiceProvider.GetRequiredService<SubActionHandlerFactory>();
            return await factory.ExecuteAsync(subAction, subActionIndex, variables, context);
        }
    }
}
