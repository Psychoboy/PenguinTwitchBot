using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.ObsConnector;
using PenguinTwitchBot.Bot.Queues;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;
using System.Globalization;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class ObsSetColorSourceColorHandler : ObsSubActionHandlerBase<ObsSetColorSourceColorType>
    {
        private readonly ILogger<ObsSetColorSourceColorHandler> _logger;

        public override SubActionTypes SupportedType => SubActionTypes.ObsSetColorSourceColor;
        protected override Guid? GetConnectionId(ObsSetColorSourceColorType subAction) => subAction.OBSConnectionId;

        public ObsSetColorSourceColorHandler(IOBSConnectionManager connectionManager, ILogger<ObsSetColorSourceColorHandler> logger) : base(connectionManager)
        {
            _logger = logger;
        }

        protected override SubActionResult ExecuteWithConnection(ObsSetColorSourceColorType colorAction, ManagedOBSConnection connection, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            if (string.IsNullOrWhiteSpace(colorAction.InputName))
                return SubActionResult.Failure(colorAction, "Input Name is required for ObsSetColorSourceColor");

            var inputName = VariableReplacer.ReplaceVariables(colorAction.InputName, variables);
            var colorHex = VariableReplacer.ReplaceVariables(colorAction.Color, variables).TrimStart('#');

            if (!TryParseAbgrColor(colorHex, out var abgrColor))
                return SubActionResult.Failure(colorAction, "Invalid color format '{Color}'. Expected #RRGGBB or #AARRGGBB", colorAction.Color);

            try
            {
                connection.Execute(obs =>
                {
                    var existingSettings = obs.GetInputSettings(inputName);
                    var settings = existingSettings?.Settings?.DeepClone() as JObject ?? new JObject();

                    settings["color"] = (long)abgrColor;
                    obs.SetInputSettings(inputName, settings, overlay: false);
                });

                _logger.LogInformation("Set color source '{Input}' color to '{Color}' in OBS connection '{Connection}'",
                    inputName, colorAction.Color, connection.Name);
            }
            catch (Exception ex)
            {
                return SubActionResult.Failure(colorAction, ex,
                    "Error setting color of color source '{Input}' in OBS connection '{Connection}'",
                    inputName, connection.Name);
            }

            return SubActionResult.Completed();
        }

        /// <summary>
        /// Parses #RRGGBB or #AARRGGBB hex to OBS ABGR unsigned int.
        /// </summary>
        private static bool TryParseAbgrColor(string hexColor, out uint abgrColor)
        {
            abgrColor = 0;
            if (hexColor.Length == 6)
            {
                // #RRGGBB -> alpha = 0xFF
                if (!uint.TryParse(hexColor, NumberStyles.HexNumber, null, out var rgb)) return false;
                byte r = (byte)((rgb >> 16) & 0xFF);
                byte g = (byte)((rgb >> 8) & 0xFF);
                byte b = (byte)(rgb & 0xFF);
                abgrColor = (0xFFu << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
                return true;
            }
            else if (hexColor.Length == 8)
            {
                // #AARRGGBB
                if (!uint.TryParse(hexColor, NumberStyles.HexNumber, null, out var argb)) return false;
                byte a = (byte)((argb >> 24) & 0xFF);
                byte r = (byte)((argb >> 16) & 0xFF);
                byte g = (byte)((argb >> 8) & 0xFF);
                byte b = (byte)(argb & 0xFF);
                abgrColor = ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
                return true;
            }
            return false;
        }
    }
}
