using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;

namespace PenguinTwitchBot.Database.Bot.Actions.SubActions.Types
{
    [SubActionMetadata(
        displayName: "Join Platforms Roulette",
        description: "Puts a viewer on a platform in the open Platforms Roulette round",
        icon: "mdi-view-column",
        color: "Info",
        category: SubActionCategories.Minigames,
        minigameGroup: MinigameGroups.Platform,
        tableName: "subactions_platform_join")]
    public class PlatformJoinType : SubActionType, ISubActionUIProvider
    {
        public PlatformJoinType()
        {
            SubActionTypes = SubActionTypes.PlatformJoin;
        }

        public string Username { get; set; } = "%User%";
        public string Input { get; set; } = "%Args%";

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null) =>
        [
            new()
            {
                PropertyName = nameof(Username),
                Label = "Username",
                FieldType = UIFieldType.Text,
                Required = true,
                HelperText = "Viewer to put on a platform. Supports variables like %User%."
            },
            new()
            {
                PropertyName = nameof(Input),
                Label = "Platform and Emote (Optional)",
                FieldType = UIFieldType.Text,
                HelperText = "Same as typing after !platform: a platform number, an emote, or both (for example 3 Kappa). Defaults to %Args%."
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
            { nameof(Username), Username },
            { nameof(Input), Input },
            { nameof(Enabled), Enabled }
        };

        public void SetValues(Dictionary<string, object?> values)
        {
            if (values.TryGetValue(nameof(Username), out var username)) Username = username as string ?? "%User%";
            if (values.TryGetValue(nameof(Input), out var input)) Input = input as string ?? "";
            if (values.TryGetValue(nameof(Enabled), out var enabled)) Enabled = enabled as bool? ?? true;
        }

        public string? Validate(Dictionary<string, object?> values) =>
            values.TryGetValue(nameof(Username), out var username) && string.IsNullOrWhiteSpace(username as string)
                ? "Username is required (use %User% for the triggering viewer)."
                : null;
    }

    [SubActionMetadata(
        displayName: "Start Platforms Roulette Round",
        description: "Opens a Platforms Roulette round for joining",
        icon: "mdi-timer-play",
        color: "Success",
        category: SubActionCategories.Minigames,
        minigameGroup: MinigameGroups.Platform,
        tableName: "subactions_platform_start_session")]
    public class PlatformStartSessionType : SubActionType, ISubActionUIProvider
    {
        public PlatformStartSessionType()
        {
            SubActionTypes = SubActionTypes.PlatformStartSession;
        }

        public string DurationSeconds { get; set; } = "";
        public string ThemeOverrideId { get; set; } = "";

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null) =>
        [
            new()
            {
                PropertyName = nameof(DurationSeconds),
                Label = "Join Time (Seconds)",
                FieldType = UIFieldType.Text,
                HelperText = "How long joining stays open. Leave blank to use the saved game settings. Supports %variables%."
            },
            new()
            {
                PropertyName = nameof(ThemeOverrideId),
                Label = "Theme Override",
                FieldType = UIFieldType.Select,
                AllowCustomValue = true,
                HelperText = "Optional theme for this round (leave default to use the active theme).",
                SelectOptions =
                [
                    new SelectOption { Value = "", Name = "Use Active Game Theme" },
                    new SelectOption { Value = "spring", Name = "Spring (Cherry Blossoms)" },
                    new SelectOption { Value = "summer", Name = "Summer (Tropical Beach)" },
                    new SelectOption { Value = "fall", Name = "Fall (Autumn Harvest)" },
                    new SelectOption { Value = "winter", Name = "Winter (Snowy Frost)" },
                    new SelectOption { Value = "halloween", Name = "Halloween (Spooky Cauldron)" },
                    new SelectOption { Value = "christmas", Name = "Christmas (Holiday Celebration)" }
                ]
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
            { nameof(DurationSeconds), DurationSeconds },
            { nameof(ThemeOverrideId), ThemeOverrideId },
            { nameof(Enabled), Enabled }
        };

        public void SetValues(Dictionary<string, object?> values)
        {
            if (values.TryGetValue(nameof(DurationSeconds), out var duration)) DurationSeconds = duration as string ?? "";
            if (values.TryGetValue(nameof(ThemeOverrideId), out var theme)) ThemeOverrideId = theme as string ?? "";
            if (values.TryGetValue(nameof(Enabled), out var enabled)) Enabled = enabled as bool? ?? true;
        }

        public string? Validate(Dictionary<string, object?> values) => null;
    }

    [SubActionMetadata(
        displayName: "Stop Platforms Roulette Round",
        description: "Stops the Platforms Roulette round without scoring it",
        icon: "mdi-timer-stop",
        color: "Warning",
        category: SubActionCategories.Minigames,
        minigameGroup: MinigameGroups.Platform,
        tableName: "subactions_platform_stop_session")]
    public class PlatformStopSessionType : SubActionType, ISubActionUIProvider
    {
        public PlatformStopSessionType()
        {
            SubActionTypes = SubActionTypes.PlatformStopSession;
        }

        public bool ClearQueue { get; set; } = true;

        public List<SubActionUIField> GetUIFields(IServiceProvider? serviceProvider = null) =>
        [
            new()
            {
                PropertyName = nameof(ClearQueue),
                Label = "Clear Queued Rounds",
                FieldType = UIFieldType.Switch,
                SwitchColor = "Primary",
                HelperText = "Also cancel any queued Platforms Roulette rounds."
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
            { nameof(ClearQueue), ClearQueue },
            { nameof(Enabled), Enabled }
        };

        public void SetValues(Dictionary<string, object?> values)
        {
            if (values.TryGetValue(nameof(ClearQueue), out var clearQueue)) ClearQueue = clearQueue as bool? ?? true;
            if (values.TryGetValue(nameof(Enabled), out var enabled)) Enabled = enabled as bool? ?? true;
        }

        public string? Validate(Dictionary<string, object?> values) => null;
    }
}
