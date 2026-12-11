using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;

namespace PenguinTwitchBot.Database.Bot.Actions.SubActions.Types
{
    [SubActionMetadata(
        displayName: "Alert",
        description: "Show an alert with text, image, or video",
        icon: "mdi-bell",
        color: "Error",
        tableName: "subactions_alert")]
    public class AlertType : SubActionType, ISubActionUIProvider
    {
        public AlertType()
        {
            SubActionTypes = SubActionTypes.Alert;
        }

        public int Duration { get; set; } = 3;
        public float Volume { get; set; } = 0.8f;
        public string CSS { get; set; } = "";
        public string File { get; set; } = "";
        public string AudioFile { get; set; } = "";
        public string AlertChannel { get; set; } = "";

        public string Generate()
        {
            var legacyFile = File.StartsWith("/media/", StringComparison.OrdinalIgnoreCase) ? string.Empty : File;
            var alertImage = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}, {1}, {2:n1}, {3}, {4}",
                legacyFile, Duration, Volume, CSS, Text);

            var payload = new Dictionary<string, object>
            {
                ["alert_image"] = alertImage,
                ["alert"] = new Dictionary<string, object>
                {
                    ["file"] = File,
                    ["duration"] = Duration,
                    ["volume"] = Volume,
                    ["css"] = CSS,
                    ["text"] = Text,
                    ["audioFile"] = AudioFile
                },
                ["ignoreIsPlaying"] = false
            };

            if (!string.IsNullOrWhiteSpace(AlertChannel))
            {
                payload["alertChannel"] = AlertChannel;
            }

            return System.Text.Json.JsonSerializer.Serialize(payload);
        }

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null)
        {
            return new List<SubActionUIField>
            {
                new()
                {
                    PropertyName = nameof(Text),
                    Label = "Alert Text",
                    FieldType = UIFieldType.Text,
                    Required = false
                },
                new()
                {
                    PropertyName = nameof(File),
                    Label = "Image/Video File",
                    FieldType = UIFieldType.Text,
                    HelperText = "Path to media file"
                },
                new()
                {
                    PropertyName = nameof(AudioFile),
                    Label = "Audio File",
                    FieldType = UIFieldType.Text,
                    HelperText = "Optional explicit media library audio file"
                },
                new()
                {
                    PropertyName = nameof(Duration),
                    Label = "Duration (seconds)",
                    FieldType = UIFieldType.Number,
                    Min = 1,
                    Max = 60
                },
                new()
                {
                    PropertyName = nameof(Volume),
                    Label = "Volume",
                    FieldType = UIFieldType.Float,
                    Min = 0f,
                    Max = 1f,
                    Step = 0.1f
                },
                new()
                {
                    PropertyName = nameof(CSS),
                    Label = "Custom CSS",
                    FieldType = UIFieldType.TextArea,
                    Lines = 2
                },
                new()
                {
                    PropertyName = nameof(Enabled),
                    Label = "Enabled",
                    FieldType = UIFieldType.Switch,
                    SwitchColor = "Success"
                },
                new()
                {
                    PropertyName = nameof(AlertChannel),
                    Label = "Alert channel",
                    FieldType = UIFieldType.Text,
                    HelperText = "Optional channel name to route this alert to a specific overlay; leave blank for default"
                }
            };
        }

        public Dictionary<string, object?> GetValues()
        {
            return new Dictionary<string, object?>
            {
                { nameof(Text), Text },
                { nameof(File), File },
                { nameof(AudioFile), AudioFile },
                { nameof(Duration), Duration },
                { nameof(Volume), Volume },
                { nameof(CSS), CSS },
                { nameof(Enabled), Enabled },
                { nameof(AlertChannel), AlertChannel }
            };
        }

        public void SetValues(Dictionary<string, object?> values)
        {
            if (values.TryGetValue(nameof(Text), out var text))
                Text = text as string ?? "";
            if (values.TryGetValue(nameof(File), out var file))
                File = file as string ?? "";
            if (values.TryGetValue(nameof(AudioFile), out var audioFile))
                AudioFile = audioFile as string ?? "";
            if (values.TryGetValue(nameof(Duration), out var duration))
                Duration = duration as int? ?? 3;
            if (values.TryGetValue(nameof(Volume), out var volume))
                Volume = volume as float? ?? 0.8f;
            if (values.TryGetValue(nameof(CSS), out var css))
                CSS = css as string ?? "";
            if (values.TryGetValue(nameof(Enabled), out var enabled))
                Enabled = enabled as bool? ?? true;
            if (values.TryGetValue(nameof(AlertChannel), out var alertChannel))
                AlertChannel = alertChannel as string ?? "";
        }

        public string? Validate(Dictionary<string, object?> values)
        {
            var text = values.TryGetValue(nameof(Text), out var textObj) ? textObj as string : null;
            var file = values.TryGetValue(nameof(File), out var fileObj) ? fileObj as string : null;
            var audioFile = values.TryGetValue(nameof(AudioFile), out var audioObj) ? audioObj as string : null;
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(file) && string.IsNullOrWhiteSpace(audioFile))
                return "Alert requires text, a media file, or an audio file";

            var duration = values.TryGetValue(nameof(Duration), out var durationObj) ? (durationObj as int? ?? 3) : 3;
            if (duration < 1 || duration > 60)
                return "Duration must be between 1 and 60 seconds";

            var volume = values.TryGetValue(nameof(Volume), out var volumeObj) ? (volumeObj as float? ?? 0.8f) : 0.8f;
            if (volume < 0 || volume > 1)
                return "Volume must be between 0 and 1";

            return null;
        }
    }
}
