using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers;

public abstract class ObsSubActionHandlerBase<TObsSubAction>(IOBSConnectionManager connectionManager)
    : SyncSubActionHandlerBase<TObsSubAction>
    where TObsSubAction : SubActionType
{
    protected IOBSConnectionManager ConnectionManager { get; } = connectionManager;

    protected abstract Guid? GetConnectionId(TObsSubAction subAction);

    protected sealed override SubActionResult ExecuteTyped(
        TObsSubAction subAction,
        ConcurrentDictionary<string, string> variables,
        ActionExecutionContext? context,
        int subActionIndex)
    {
        var connectionId = GetConnectionId(subAction);
        if (!connectionId.HasValue)
        {
            return SubActionResult.Failure(subAction, $"{SupportedType} SubAction missing connection ID");
        }

        var connection = ConnectionManager.GetManagedConnection(connectionId.Value);
        if (connection == null)
        {
            return SubActionResult.Failure(subAction, "OBS connection with ID {Id} not found", connectionId.Value);
        }

        if (!connection.IsConnected)
        {
            return SubActionResult.Failure(subAction, "OBS connection '{Name}' is not connected", connection.Name);
        }

        return ExecuteWithConnection(subAction, connection, variables, context, subActionIndex);
    }

    protected abstract SubActionResult ExecuteWithConnection(
        TObsSubAction subAction,
        ManagedOBSConnection connection,
        ConcurrentDictionary<string, string> variables,
        ActionExecutionContext? context,
        int subActionIndex);
}
