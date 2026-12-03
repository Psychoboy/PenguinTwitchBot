namespace PenguinTwitchBot.Database.Bot.Models;

public sealed class HomepageLayoutConfig
{
    public List<HomepageWidgetConfig> Widgets { get; set; } = [];
}

public sealed class HomepageWidgetConfig
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string Type { get; set; } = string.Empty;

    public string? Title { get; set; }

    public int? SongLimit { get; set; }

    public int? Months { get; set; }

    /// <summary>
    /// For TopSubscribers widget: "toggle", "total", or "consecutive".
    /// </summary>
    public string? SubscriberMetricMode { get; set; }

    public List<HomepageCounterItemConfig> Counters { get; set; } = [];
}

public sealed class HomepageCounterItemConfig
{
    public string CounterType { get; set; } = "generic"; // "generic" or "death"

    public string CounterName { get; set; } = string.Empty;

    public string? CustomLabel { get; set; }
}

public sealed class HomepageWidgetDefinition
{
    public HomepageWidgetDefinition(
        string type,
        string displayName,
        string description,
        bool supportsTitle = false,
        bool supportsSongLimit = false,
        bool supportsMonths = false,
        bool streamerOnly = false)
    {
        Type = type;
        DisplayName = displayName;
        Description = description;
        SupportsTitle = supportsTitle;
        SupportsSongLimit = supportsSongLimit;
        SupportsMonths = supportsMonths;
        StreamerOnly = streamerOnly;
    }

    public string Type { get; }

    public string DisplayName { get; }

    public string Description { get; }

    public bool SupportsTitle { get; }

    public bool SupportsSongLimit { get; }

    public bool SupportsMonths { get; }

    public bool StreamerOnly { get; }
}

public static class HomepageWidgetCatalog
{
    public const string Giveaway = "giveaway";
    public const string StreamerTools = "streamer-tools";
    public const string StreamSchedule = "stream-schedule";
    public const string SongRequests = "song-requests";
    public const string TopRequestedSongs = "top-requested-songs";
    public const string Counters = "counters";
    public const string TopSubscribers = "top-subscribers";
    public const string LiveGames = "live-games";

    public static readonly IReadOnlyList<HomepageWidgetDefinition> Definitions =
    [
        new HomepageWidgetDefinition(
            Giveaway,
            "Giveaway",
            "Shows bonus points and the current giveaway."),
        new HomepageWidgetDefinition(
            StreamerTools,
            "Streamer Tools",
            "Quick controls and the message sender, visible to the streamer only.",
            streamerOnly: true),
        new HomepageWidgetDefinition(
            StreamSchedule,
            "Stream Schedule",
            "Shows the next scheduled streams."),
        new HomepageWidgetDefinition(
            SongRequests,
            "Song Requests",
            "Shows the current song request queue.",
            supportsTitle: true,
            supportsSongLimit: true),
        new HomepageWidgetDefinition(
            TopRequestedSongs,
            "Top Requested Songs",
            "Shows the most requested songs.",
            supportsTitle: true,
            supportsMonths: true),
        new HomepageWidgetDefinition(
            Counters,
            "Counters",
            "Displays one or more counters with quick controls for the streamer.",
            supportsTitle: true,
            streamerOnly: false),
        new HomepageWidgetDefinition(
            TopSubscribers,
            "Top Subscribers",
            "Shows the top 10 current subscribers by total or consecutive months.",
            supportsTitle: true,
            streamerOnly: false),
        new HomepageWidgetDefinition(
            LiveGames,
            "Live Games",
            "Shows ongoing minigames, raffles, Starship Expedition voting, and Fishing cast.",
            supportsTitle: true,
            streamerOnly: false),
    ];

    public static HomepageLayoutConfig CreateDefaultLayout() => new()
    {
        Widgets =
        [
            CreateDefaultWidget(Giveaway),
            CreateDefaultWidget(StreamerTools),
            CreateDefaultWidget(StreamSchedule),
            CreateDefaultWidget(SongRequests),
            CreateDefaultWidget(TopRequestedSongs),
        ]
    };

    public static HomepageWidgetConfig CreateDefaultWidget(string type)
    {
        return type switch
        {
            Giveaway => new HomepageWidgetConfig { Type = Giveaway },
            StreamerTools => new HomepageWidgetConfig { Type = StreamerTools },
            StreamSchedule => new HomepageWidgetConfig { Type = StreamSchedule },
            SongRequests => new HomepageWidgetConfig
            {
                Type = SongRequests,
                Title = "Next 5 Song Requests",
                SongLimit = 5
            },
            TopRequestedSongs => new HomepageWidgetConfig
            {
                Type = TopRequestedSongs,
                Title = "Top 5 Requested Songs",
                Months = 3
            },
            Counters => new HomepageWidgetConfig
            {
                Type = Counters,
                Title = "Counters",
                Counters = []
            },
            TopSubscribers => new HomepageWidgetConfig
            {
                Type = TopSubscribers,
                Title = "Top Subscribers",
                SubscriberMetricMode = "toggle"
            },
            LiveGames => new HomepageWidgetConfig
            {
                Type = LiveGames,
                Title = "Live Stream Games"
            },
            _ => new HomepageWidgetConfig { Type = type }
        };
    }

    public static HomepageLayoutConfig Normalize(HomepageLayoutConfig? layout)
    {
        var normalized = new HomepageLayoutConfig();

        if (layout?.Widgets == null)
        {
            return normalized;
        }

        foreach (var widget in layout.Widgets)
        {
            normalized.Widgets.Add(Normalize(widget));
        }

        return normalized;
    }

    public static HomepageWidgetConfig Normalize(HomepageWidgetConfig? widget)
    {
        var normalized = widget ?? new HomepageWidgetConfig();

        if (normalized.Id == Guid.Empty)
        {
            normalized.Id = Guid.CreateVersion7();
        }

        normalized.Type = string.IsNullOrWhiteSpace(normalized.Type)
            ? Giveaway
            : normalized.Type.Trim();
        normalized.Title = string.IsNullOrWhiteSpace(normalized.Title) ? null : normalized.Title.Trim();
        if (string.Equals(normalized.Type, TopSubscribers, StringComparison.OrdinalIgnoreCase))
        {
            var mode = (normalized.SubscriberMetricMode ?? "toggle").Trim().ToLowerInvariant();
            normalized.SubscriberMetricMode = mode is "total" or "consecutive" or "toggle" ? mode : "toggle";
        }
        normalized.Counters = normalized.Counters?
            .Where(c => !string.IsNullOrWhiteSpace(c.CounterName) || string.Equals(c.CounterType, "death", StringComparison.OrdinalIgnoreCase))
            .Select(c => new HomepageCounterItemConfig
            {
                CounterType = string.Equals(c.CounterType, "death", StringComparison.OrdinalIgnoreCase) ? "death" : "generic",
                CounterName = (c.CounterName ?? string.Empty).Trim(),
                CustomLabel = string.IsNullOrWhiteSpace(c.CustomLabel) ? null : c.CustomLabel.Trim()
            })
            .ToList() ?? [];

        return normalized;
    }

    public static bool TryGetDefinition(string type, out HomepageWidgetDefinition definition)
    {
        definition = Definitions.FirstOrDefault(x => string.Equals(x.Type, type, StringComparison.OrdinalIgnoreCase))
            ?? new HomepageWidgetDefinition(type, type, "This widget type is not available in the current build.");
        return Definitions.Any(x => string.Equals(x.Type, type, StringComparison.OrdinalIgnoreCase));
    }

    public static string GetDisplayName(string type)
    {
        return TryGetDefinition(type, out var definition) ? definition.DisplayName : type;
    }

    public static string GetDescription(string type)
    {
        return TryGetDefinition(type, out var definition) ? definition.Description : "Unknown widget type.";
    }
}