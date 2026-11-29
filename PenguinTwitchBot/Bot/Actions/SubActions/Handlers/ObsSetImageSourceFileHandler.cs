using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetImageSourceFileHandler : ObsSubActionHandlerBase<ObsSetImageSourceFileType>
    {
        private readonly ILogger<ObsSetImageSourceFileHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetImageSourceFile;
        protected override Guid? GetConnectionId(ObsSetImageSourceFileType subAction) => subAction.OBSConnectionId;

        public ObsSetImageSourceFileHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetImageSourceFileHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetImageSourceFileType imageAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(imageAction.InputName))
                return SubActionResult.Failure(imageAction, "Input Name is required for ObsSetImageSourceFile");

            if (string.IsNullOrWhiteSpace(imageAction.FilePath))
                return SubActionResult.Failure(imageAction, "File Path is required for ObsSetImageSourceFile");

            var inputName = VariableReplacer.ReplaceVariables(imageAction.InputName, variables);
            var filePath = VariableReplacer.ReplaceVariables(imageAction.FilePath, variables);

            try
            {
                connection.Execute(obs =>
                {
                    var existingSettings = obs.GetInputSettings(inputName);
                    var settings = existingSettings?.Settings?.DeepClone() as JObject ?? new JObject();

                    settings["file"] = filePath;
                    obs.SetInputSettings(inputName, settings, overlay: false);
                });

                _logger.LogInformation("Set image source '{Input}' file to '{File}' in OBS connection '{Connection}'",
                    inputName, filePath, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(imageAction, ex,
                    "Error setting file of image source '{Input}' in OBS connection '{Connection}'",
                    inputName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
