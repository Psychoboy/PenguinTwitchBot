using System.Globalization;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using PenguinTwitchBot.Database.Bot.Models.Overlay;

namespace PenguinTwitchBot.Database.Bot.Actions.SubActions.Types
{
    [SubActionMetadata(
        displayName: "Emote Effect",
        description: "Shows an emote effect such as rain, explode or spell text on the Emote Effects overlay widget",
        icon: "mdi-emoticon-excited",
        color: "Warning",
        tableName: "subactions_emote_effect",
        category: SubActionCategories.ChatAndMedia)]
    public class EmoteEffectType : SubActionType, ISubActionUIProvider
    {
        public EmoteEffectType() => SubActionTypes = SubActionTypes.EmoteEffect;

        public string Effect { get; set; } = EmoteEffectKinds.Rain;
        public string Emotes { get; set; } = "";
        public string Count { get; set; } = "";
        public string DurationMs { get; set; } = "";
        public string Size { get; set; } = "";
        public string Spin { get; set; } = "";
        public string SpellText { get; set; } = "";
        public bool IgnoreLimits { get; set; }

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null) =>
        [
            new()
            {
                PropertyName = nameof(Effect),
                Label = "Effect",
                FieldType = UIFieldType.Select,
                Required = true,
                SelectOptions = EmoteEffectKinds.All.Select(kind => new SelectOption { Value = kind, Name = EmoteEffectKinds.DisplayNames[kind] }).ToList(),
                HelperText = "Count, duration, size and spin default to this effect's settings on the Emote Effects page."
            },
            new()
            {
                PropertyName = nameof(Emotes),
                Label = "Emotes",
                FieldType = UIFieldType.EmoteList,
                HelperText = "Pick one or more emotes or images, or add %Emote% or %Args% to use the ones from the trigger. Leave empty to use the fallback emotes."
            },
            new()
            {
                PropertyName = nameof(SpellText),
                Label = "Text (Spell Text only)",
                FieldType = UIFieldType.Text,
                HelperText = "The text drawn out of emotes, e.g. %DisplayName% RAID. Letters, numbers, spaces, ! and ?, up to 30. Spell Text uses one emote per dot of its letters, so Count and Size don't apply."
            },
            new()
            {
                PropertyName = nameof(Count),
                Label = "Count (Optional)",
                FieldType = UIFieldType.Text,
                HelperText = "How many emotes (1-500). Supports %variables% and $math(expression)$, e.g. $math(%Amount% / 10)$."
            },
            new()
            {
                PropertyName = nameof(DurationMs),
                Label = "Duration in ms (Optional)",
                FieldType = UIFieldType.Text,
                HelperText = "500-60000. Supports %variables% and $math(expression)$."
            },
            new()
            {
                PropertyName = nameof(Size),
                Label = "Size in px (Optional)",
                FieldType = UIFieldType.Text,
                HelperText = "8-1080. Supports %variables% and $math(expression)$."
            },
            new()
            {
                PropertyName = nameof(Spin),
                Label = "Spin (Optional)",
                FieldType = UIFieldType.Select,
                SelectOptions = EmoteSpinModes.All.Select(mode => new SelectOption { Value = mode, Name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(mode) }).ToList()
            },
            new()
            {
                PropertyName = nameof(IgnoreLimits),
                Label = "Ignore Limits",
                FieldType = UIFieldType.Switch,
                HelperText = "Skip the emotes-per-second and max-per-effect limits. Use it for your own events, like a raid, not for viewer redeems."
            },
            new()
            {
                PropertyName = nameof(Enabled),
                Label = "Enabled",
                FieldType = UIFieldType.Switch,
                SwitchColor = "Success"
            }
        ];

        public Dictionary<string, object?> GetValues() => new()
        {
            { nameof(Effect), Effect },
            { nameof(Emotes), Emotes },
            { nameof(SpellText), SpellText },
            { nameof(Count), Count },
            { nameof(DurationMs), DurationMs },
            { nameof(Size), Size },
            { nameof(Spin), Spin },
            { nameof(IgnoreLimits), IgnoreLimits },
            { nameof(Enabled), Enabled }
        };

        public void SetValues(Dictionary<string, object?> values)
        {
            if (values.TryGetValue(nameof(Effect), out var effect)) Effect = effect as string ?? EmoteEffectKinds.Rain;
            if (values.TryGetValue(nameof(Emotes), out var emotes)) Emotes = emotes as string ?? "";
            if (values.TryGetValue(nameof(SpellText), out var text)) SpellText = text as string ?? "";
            if (values.TryGetValue(nameof(Count), out var count)) Count = count as string ?? "";
            if (values.TryGetValue(nameof(DurationMs), out var duration)) DurationMs = duration as string ?? "";
            if (values.TryGetValue(nameof(Size), out var size)) Size = size as string ?? "";
            if (values.TryGetValue(nameof(Spin), out var spin)) Spin = spin as string ?? "";
            if (values.TryGetValue(nameof(IgnoreLimits), out var ignore)) IgnoreLimits = ignore as bool? ?? false;
            if (values.TryGetValue(nameof(Enabled), out var enabled)) Enabled = enabled as bool? ?? true;
        }

        public string? Validate(Dictionary<string, object?> values)
        {
            var effect = ValueOf(values, nameof(Effect));
            if (!EmoteEffectKinds.IsKnown(effect)) return "Choose an effect.";
            if (effect == EmoteEffectKinds.Spell && string.IsNullOrWhiteSpace(ValueOf(values, nameof(SpellText))))
                return "Spell Text needs the text to draw.";
            var spin = ValueOf(values, nameof(Spin));
            if (spin.Length > 0 && !EmoteSpinModes.All.Contains(spin)) return "Choose a valid spin.";
            return ValidateInteger(values, nameof(Count), 1, 500, "Count")
                ?? ValidateInteger(values, nameof(DurationMs), 500, 60000, "Duration")
                ?? ValidateInteger(values, nameof(Size), 8, 1080, "Size");
        }

        private static string ValueOf(Dictionary<string, object?> values, string propertyName) =>
            values.TryGetValue(propertyName, out var value) && value != null
                ? (value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ToString())?.Trim() ?? ""
                : "";

        private static string? ValidateInteger(Dictionary<string, object?> values, string propertyName, int min, int max, string label)
        {
            var text = ValueOf(values, propertyName);
            if (text.Length == 0 || text.Contains('%') || text.Contains("$math(", StringComparison.OrdinalIgnoreCase)) return null;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= min && parsed <= max
                ? null
                : $"{label} must be empty or a whole number between {min} and {max}.";
        }
    }
}
