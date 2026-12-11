using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;

namespace PenguinTwitchBot.Database.Bot.Actions.SubActions.Types
{
    [SubActionMetadata(
        displayName: "Raffle Enter",
        description: "Add the current command user to a running raffle",
        icon: "mdi-cog",
        color: "Success",
        tableName: "subactions_raffleenter")]
    public class RaffleEnterType : SubActionType, ISubActionUIProvider
    {
        public RaffleEnterType() => SubActionTypes = SubActionTypes.RaffleEnter;

        public string RaffleKey { get; set; } = string.Empty;

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null) =>
        [
            new() { PropertyName = nameof(RaffleKey), Label = "Raffle Key", FieldType = UIFieldType.Text, Required = true, HelperText = "Must match the Raffle Key set in the Raffle Start sub-action." },
            new() { PropertyName = nameof(Enabled), Label = "Enabled", FieldType = UIFieldType.Switch, SwitchColor = "Success", DefaultValue = true }
        ];

        public Dictionary<string, object?> GetValues() => new()
        {
            [nameof(RaffleKey)] = RaffleKey,
            [nameof(Enabled)] = Enabled
        };

        public void SetValues(Dictionary<string, object?> values)
        {
            RaffleKey = values.GetValueOrDefault(nameof(RaffleKey))?.ToString() ?? string.Empty;
            Enabled = bool.TryParse(values.GetValueOrDefault(nameof(Enabled))?.ToString(), out var enabled) ? enabled : true;
        }

        public string? Validate(Dictionary<string, object?> values)
        {
            return string.IsNullOrWhiteSpace(values.GetValueOrDefault(nameof(RaffleKey))?.ToString())
                ? "Raffle Key is required"
                : null;
        }
    }
}