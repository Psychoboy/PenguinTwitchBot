using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions;

public abstract class SubActionHandlerBase<TSubAction> : ISubActionHandler
    where TSubAction : SubActionType
{
    public abstract SubActionTypes SupportedType { get; }

    public Task<SubActionResult> ExecuteAsync(
        SubActionType subAction,
        ConcurrentDictionary<string, string> variables,
        ActionExecutionContext? context = null,
        int subActionIndex = -1)
    {
        if (subAction is not TSubAction typed)
        {
            return Task.FromResult(SubActionResult.Failure(
                subAction,
                $"SubAction with type {SupportedType} is not of {typeof(TSubAction).Name} class"));
        }

        return ExecuteTypedAsync(typed, variables, context, subActionIndex);
    }

    protected abstract Task<SubActionResult> ExecuteTypedAsync(
        TSubAction subAction,
        ConcurrentDictionary<string, string> variables,
        ActionExecutionContext? context,
        int subActionIndex);
}

public abstract class SyncSubActionHandlerBase<TSubAction> : SubActionHandlerBase<TSubAction>
    where TSubAction : SubActionType
{
    protected sealed override Task<SubActionResult> ExecuteTypedAsync(
        TSubAction subAction,
        ConcurrentDictionary<string, string> variables,
        ActionExecutionContext? context,
        int subActionIndex) =>
        Task.FromResult(ExecuteTyped(subAction, variables, context, subActionIndex));

    protected abstract SubActionResult ExecuteTyped(
        TSubAction subAction,
        ConcurrentDictionary<string, string> variables,
        ActionExecutionContext? context,
        int subActionIndex);
}
