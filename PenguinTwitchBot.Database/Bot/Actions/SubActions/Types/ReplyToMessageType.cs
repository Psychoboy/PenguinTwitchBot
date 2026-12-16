using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;

namespace PenguinTwitchBot.Database.Bot.Actions.SubActions.Types
{
    [SubActionMetadata(
        displayName: "Reply to Message",
        description: "Reply to the message",
        icon: "mdi-reply",
        color: "Primary",
        tableName: "subactions_replytomessage")]
    public class ReplyToMessageType : ChatType, ISubActionUIProvider
    {
        public ReplyToMessageType() { SubActionTypes = SubActionTypes.ReplyToMessage; }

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
                    HelperText = "Use variables like %user%, %target%, %random(1, 100)%, %message%.",
                    Lines = 3
                },
                new()
                {
                    PropertyName = nameof(UseBot),
                    Label = "Use Bot Account",
                    FieldType = UIFieldType.Switch,
                    HelperText = "When there is no chat message to reply to, send as the bot account instead of the broadcaster. Replies always come from the bot.",
                    SwitchColor = "Primary"
                },
                new()
                {
                    PropertyName = nameof(FallBack),
                    Label = "Fall Back to Broadcaster",
                    FieldType = UIFieldType.Switch,
                    HelperText = "If the bot cannot send the reply (not connected, or Twitch drops the message), send it as the broadcaster instead, mentioning the viewer.",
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
                Text = text as string ?? "%message%";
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
