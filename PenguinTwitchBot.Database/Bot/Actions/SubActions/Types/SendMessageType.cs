using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;

namespace PenguinTwitchBot.Database.Bot.Actions.SubActions.Types
{
    [SubActionMetadata(
        displayName: "Send Message",
        description: "Send a chat message to Twitch",
        icon: "mdi-message-text",
        color: "Primary",
        tableName: "subactions_sendmessage")]
    public class SendMessageType : ChatType, ISubActionUIProvider
    {
        public SendMessageType()
        {
            SubActionTypes = SubActionTypes.SendMessage;
        }

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null)
        {
            return new List<SubActionUIField>
            {
                new()
                {
                    PropertyName = nameof(Text),
                    Label = "Message",
                    FieldType = UIFieldType.TextArea,
                    Required = true,
                    HelperText = "Use variables like %user%, %target%, %random(1, 100)%, etc.",
                    Lines = 3
                },
                new()
                {
                    PropertyName = nameof(UseBot),
                    Label = "Use Bot Account",
                    FieldType = UIFieldType.Switch,
                    HelperText = "Send as the bot account. When off, the message is sent as the broadcaster.",
                    SwitchColor = "Primary"
                },
                new()
                {
                    PropertyName = nameof(FallBack),
                    Label = "Fall Back to Broadcaster",
                    FieldType = UIFieldType.Switch,
                    HelperText = "If the bot account cannot send (not connected, or Twitch drops the message), send it as the broadcaster instead.",
                    SwitchColor = "Primary"
                },
                new()
                {
                    PropertyName = nameof(StreamOnly),
                    Label = "This Channel Only (Shared Chat)",
                    FieldType = UIFieldType.Switch,
                    HelperText = "During a Shared Chat session, show bot messages only in this channel instead of every channel in the session.",
                    SwitchColor = "Primary"
                },
                new()
                {
                    PropertyName = nameof(Enabled),
                    Label = "Enabled",
                    FieldType = UIFieldType.Switch,
                    SwitchColor = "Success"
                }
            };
        }

        public Dictionary<string, object?> GetValues()
        {
            return new Dictionary<string, object?>
            {
                { nameof(Text), Text },
                { nameof(UseBot), UseBot },
                { nameof(FallBack), FallBack },
                { nameof(StreamOnly), StreamOnly },
                { nameof(Enabled), Enabled }
            };
        }

        public void SetValues(Dictionary<string, object?> values)
        {
            if (values.TryGetValue(nameof(Text), out var text))
                Text = text as string ?? "";
            if (values.TryGetValue(nameof(UseBot), out var useBot))
                UseBot = useBot as bool? ?? true;
            if (values.TryGetValue(nameof(FallBack), out var fallBack))
                FallBack = fallBack as bool? ?? true;
            if (values.TryGetValue(nameof(StreamOnly), out var streamOnly))
                StreamOnly = streamOnly as bool? ?? true;
            if (values.TryGetValue(nameof(Enabled), out var enabled))
                Enabled = enabled as bool? ?? true;
        }

        public string? Validate(Dictionary<string, object?> values)
        {
            if (!values.TryGetValue(nameof(Text), out var text) || string.IsNullOrWhiteSpace(text as string))
                return "Message is required";
            return null;
        }
    }
}
