using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.ObsConnector;
using OBSWebsocketDotNet.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsTriggerHotkeyHandler : ObsSubActionHandlerBase<ObsTriggerHotkeyType>
    {
        private readonly ILogger<ObsTriggerHotkeyHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsTriggerHotkey;
        protected override Guid? GetConnectionId(ObsTriggerHotkeyType subAction) => subAction.OBSConnectionId;

        public ObsTriggerHotkeyHandler(
            IOBSConnectionManager connectionManager,
            ILogger<ObsTriggerHotkeyHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsTriggerHotkeyType hotkeyType, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            // Replace variables in hotkey name
            var hotkeyName = VariableReplacer.ReplaceVariables(hotkeyType.HotkeyName, variables);

            // Try to parse as OBSHotkey enum, fallback to string
            if (Enum.TryParse<OBSHotkey>(hotkeyName, out var obsHotkey))
            {
                connection.Execute(obs => obs.TriggerHotkeyByKeySequence(obsHotkey));
                _logger.LogDebug("Triggered OBS hotkey {Hotkey} on connection '{Connection}'", 
                    hotkeyName, connection.Name);
            }
            else
            {
                connection.Execute(obs => obs.TriggerHotkeyByName(hotkeyName));
                _logger.LogDebug("Triggered OBS hotkey '{Hotkey}' on connection '{Connection}'", 
                    hotkeyName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
