using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Features;

namespace PenguinTwitchBot.Bot.Actions.SubActions
{
    public class SubActionHandlerFactory(
        IEnumerable<ISubActionHandler> handlers, 
        ILogger<SubActionHandlerFactory> logger,
        IServiceScopeFactory serviceScopeFactory,
        IFeatureRuntimeCoordinator featureRuntimeCoordinator)
    {
        private readonly Dictionary<SubActionTypes, ISubActionHandler> _handlers = handlers.ToDictionary(h => h.SupportedType);

        public async Task<SubActionResult> ExecuteAsync(SubActionType subAction, int subActionIndex, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context = null)
        {
            if (_handlers.TryGetValue(subAction.SubActionTypes, out var handler))
            {
                if(!subAction.Enabled)
                {
                    logger.LogInformation("Sub action {subAction.Text} was disabled so skipping", subAction.Text);
                    return SubActionResult.Completed();
                }

                if (!SubActionFeatureGate.IsAvailable(subAction.SubActionTypes, featureRuntimeCoordinator))
                {
                    logger.LogInformation(
                        "Sub action {SubActionType} is disabled by feature runtime state and was skipped",
                        subAction.SubActionTypes);
                    return SubActionResult.Completed();
                }

                var subActionTypeName = subAction.SubActionTypes.ToString();
                var description = !string.IsNullOrEmpty(subAction.Text) ? subAction.Text : null;

                // Capture the actual index from the logger (it auto-assigns based on list position)
                int actualIndex = subActionIndex;
                if (context != null)
                {
                    actualIndex = context.BeginSubAction(subActionIndex, subActionTypeName, description);
                }
                else
                {
                    logger.LogWarning("Executing SubAction {SubActionType} without execution context - logs will not be recorded", 
                        subActionTypeName);
                }

                try
                {
                    // Always create a new scope to prevent DbContext sharing in concurrent scenarios
                    // This ensures thread-safety for all scoped services at negligible performance cost
                    await using var scope = serviceScopeFactory.CreateAsyncScope();

                    // Resolve handler from new scope, fall back to original if not available and log it as it should not happen
                    // since all handlers should automatically be registered. This is to ensure that if a handler has any scoped dependencies,
                    // they are properly isolated in concurrent execution scenarios.
                    var handlerType = handler.GetType();
                    if (scope.ServiceProvider.GetService(handlerType) is not ISubActionHandler scopedHandler)
                    {
                        logger.LogWarning("Unable to resolve scoped handler of concrete type {HandlerType} for SubActionType {SubActionType}. Falling back to the original handler instance, " +
                            "which may bypass intended scoped-service concurrency isolation. Ensure the concrete handler type is registered with DI.", 
                            handlerType.FullName, subAction.SubActionTypes);
                        scopedHandler = handler;
                    }

                    // Pass the context and the ACTUAL index returned from BeginSubAction
                    var result = await scopedHandler.ExecuteAsync(subAction, variables, context, actualIndex);
                    switch (result.Outcome)
                    {
                        case SubActionOutcome.Completed:
                            context?.CompleteSubAction(actualIndex);
                            break;
                        case SubActionOutcome.Break:
                            context?.LogMessage(actualIndex, "Break encountered, stopping further execution of this action.");
                            context?.CompleteSubAction(actualIndex);
                            break;
                        case SubActionOutcome.UserFacingFailure:
                        case SubActionOutcome.Failure:
                            context?.FailSubAction(actualIndex, result.Message ?? "Sub-action failed.");
                            break;
                    }
                    return result;
                }
                catch (Exception ex)
                {
                    context?.FailSubAction(actualIndex, ex.Message);
                    throw;
                }
            }
            else
            {
                logger.LogWarning("No handler found for SubActionType: {SubActionType}", subAction.SubActionTypes);
                return SubActionResult.Completed();
            }
        }
    }
}
