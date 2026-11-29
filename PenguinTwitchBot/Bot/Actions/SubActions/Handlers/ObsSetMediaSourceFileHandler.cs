using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetMediaSourceFileHandler : ObsSubActionHandlerBase<ObsSetMediaSourceFileType>
    {
        private readonly ILogger<ObsSetMediaSourceFileHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetMediaSourceFile;
        protected override Guid? GetConnectionId(ObsSetMediaSourceFileType subAction) => subAction.OBSConnectionId;

        public ObsSetMediaSourceFileHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetMediaSourceFileHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetMediaSourceFileType mediaFileAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(mediaFileAction.InputName))
                return SubActionResult.Failure(mediaFileAction, "Input Name is required for ObsSetMediaSourceFile");

            if (string.IsNullOrWhiteSpace(mediaFileAction.FilePath))
                return SubActionResult.Failure(mediaFileAction, "File Path is required for ObsSetMediaSourceFile");

            var inputName = VariableReplacer.ReplaceVariables(mediaFileAction.InputName, variables);
            var filePath = VariableReplacer.ReplaceVariables(mediaFileAction.FilePath, variables);

            try
            {
                connection.Execute(obs =>
                {
                    var existingSettings = obs.GetInputSettings(inputName);
                    var settings = existingSettings?.Settings?.DeepClone() as JObject ?? new JObject();

                    // ffmpeg_source uses "local_file" for local files
                    settings["local_file"] = filePath;
                    obs.SetInputSettings(inputName, settings, overlay: false);
                });

                _logger.LogInformation("Set media source '{Input}' file to '{File}' in OBS connection '{Connection}'",
                    inputName, filePath, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(mediaFileAction, ex,
                    "Error setting file of media source '{Input}' in OBS connection '{Connection}'",
                    inputName, connection.Name);
            }

            return SubActionResult.Completed();
        }
    }
}
