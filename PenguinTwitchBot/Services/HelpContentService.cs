using System.Collections.Concurrent;

namespace PenguinTwitchBot.Services;

public record HelpTabItem(string Title, string Icon, string Markdown);

public record HelpTopic(string Id, string Title, string Icon, List<HelpTabItem> Tabs, string? Markdown = null);

public interface IHelpContentService
{
    Task<HelpTopic?> GetTopicAsync(string topicId);
    Task<string> GetMarkdownFileAsync(string relativePath);
}

public class HelpContentService(IWebHostEnvironment environment) : IHelpContentService
{
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, (string Title, string Icon, (string TabTitle, string TabIcon, string File)[] Tabs)> _topicDefinitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bot-auth"] = (
            "Bot Authentication Guide",
            "Security",
            [
                ("Account Roles", "People", "bot-auth/roles.md"),
                ("Tokens & Refresh", "Autorenew", "bot-auth/tokens.md"),
                ("Troubleshooting", "Build", "bot-auth/troubleshooting.md"),
                ("Twitch App & Extension", "Extension", "bot-auth/app-and-extension.md")
            ]
        ),
        ["integrations"] = (
            "Integrations Guide",
            "Extension",
            [
                ("YouTube", "OndemandVideo", "integrations/youtube.md"),
                ("Discord", "Forum", "integrations/discord.md"),
                ("Weather", "Cloud", "integrations/weather.md"),
                ("OpenAI", "Psychology", "integrations/openai.md")
            ]
        ),
        ["app-settings"] = (
            "Bot Settings Guide",
            "SettingsSuggest",
            [
                ("General & Branding", "Palette", "app-settings/general.md"),
                ("Data Retention", "Storage", "app-settings/retention.md"),
                ("Feature Services", "MiscellaneousServices", "app-settings/features.md"),
                ("Scheduled Jobs & Cron", "Schedule", "app-settings/cron.md")
            ]
        ),
        ["raid-history"] = (
            "Raid History Guide",
            "History",
            [
                ("Overview", "History", "raid-history/overview.md"),
                ("Filters & Cleanup", "FilterAlt", "raid-history/filters-cleanup.md"),
                ("Triggers & Rewards", "Bolt", "raid-history/triggers-rewards.md")
            ]
        ),
        ["music-player"] = (
            "Music Player Guide",
            "MusicNote",
            [
                ("Playback & Queue", "PlayCircle", "music/player.md"),
                ("Playlists & Pooling", "QueueMusic", "music/multi-playlist.md"),
                ("Sub-Actions & Controls", "Bolt", "music/subactions.md")
            ]
        ),
        ["playlists"] = (
            "Playlists Guide",
            "LibraryMusic",
            [
                ("Playlist Management", "LibraryMusic", "music/playlists.md"),
                ("YouTube Import", "YouTube", "music/import.md"),
                ("Multi-Playlist Selection", "Checklist", "music/multi-playlist.md")
            ]
        ),
        ["banned-songs"] = (
            "Banned Songs Guide",
            "Block",
            [
                ("Banned Songs", "Block", "music/banned-songs.md"),
                ("Triggers & Automation", "Bolt", "music/banned-triggers.md")
            ]
        ),
        ["song-cooldowns"] = (
            "Song Cooldowns Guide",
            "Timer",
            [
                ("Cooldown Rules", "Timer", "music/cooldowns.md"),
                ("Responses & Automation", "Chat", "music/cooldown-responses.md")
            ]
        ),
        ["overlay-editor"] = (
            "Overlay Editor Guide",
            "Dashboard",
            [
                ("Canvas & Layouts", "Dashboard", "overlay/editor.md"),
                ("Widget Catalog", "Widgets", "overlay/widgets.md"),
                ("OBS & Sub-Actions", "SettingsInputComponent", "overlay/obs-integration.md")
            ]
        ),
        ["stream-timer"] = (
            "Stream Timer Guide",
            "Timer",
            [
                ("Timer Controls", "Timer", "stream-timer/overview.md"),
                ("Sub-Actions & Automation", "Bolt", "stream-timer/subactions.md")
            ]
        ),
        ["credits"] = (
            "Stream Credits Guide",
            "MovieFilter",
            [
                ("Overview & OBS Setup", "MovieFilter", "credits/overview.md"),
                ("Sections & Time Windows", "ViewList", "credits/sections-time-window.md"),
                ("Themes, Media & Custom CSS", "Palette", "credits/themes-css.md"),
                ("Actions, Triggers & Test Modes", "Bolt", "credits/automation.md")
            ]
        ),
        ["themes"] = (
            "Themes Guide",
            "Palette",
            [
                ("Palettes & Modes", "ColorLens", "themes/palettes.md"),
                ("Defaults & Presets", "DashboardCustomize", "themes/presets.md")
            ]
        ),
        ["websocket-settings"] = (
            "Websocket Queues Guide",
            "Cable",
            [
                ("Queue Capacities", "Layers", "websockets/queues.md"),
                ("Connections & Topics", "Sensors", "websockets/connections.md"),
                ("Troubleshooting", "Build", "websockets/troubleshooting.md")
            ]
        ),
        ["backups"] = (
            "Backups Guide",
            "Backup",
            [
                ("Backup & Restore", "Restore", "backups/overview.md"),
                ("Retention Policies", "Schedule", "backups/retention.md")
            ]
        ),
        ["updates-logs"] = (
            "Updates & Logs Guide",
            "Update",
            [
                ("Application Updates", "SystemUpdate", "updates/updates.md"),
                ("Release Channels", "AltRoute", "updates/channels.md"),
                ("Live Logs & Debugging", "Terminal", "updates/logs.md")
            ]
        ),
        ["validation-status"] = (
            "Validation Status Guide",
            "BugReport",
            [
                ("Overview", "FactCheck", "validation/overview.md"),
                ("What Gets Checked", "Rule", "validation/rules.md"),
                ("Fixing Issues", "BuildCircle", "validation/repair.md")
            ]
        ),
        ["voices"] = (
            "Voices Guide",
            "RecordVoiceOver",
            [
                ("TTS Engines", "SettingsVoice", "voices/engines.md"),
                ("User Assigned Voices", "Person", "voices/user-voices.md"),
                ("Pronunciations", "Spellcheck", "voices/pronunciations.md"),
                ("Commands & Sub-Actions", "Bolt", "voices/commands.md")
            ]
        ),
        ["obs-connections"] = (
            "OBS Connections Guide",
            "Videocam",
            [
                ("WebSocket Setup", "Cable", "obs/connections.md"),
                ("OBS Sub-Actions", "Bolt", "obs/subactions.md"),
                ("Troubleshooting", "Build", "obs/troubleshooting.md")
            ]
        ),
        ["channel-points"] = (
            "Channel Points Guide",
            "Stars",
            [
                ("Custom Rewards", "CardGiftcard", "channel-points/rewards.md"),
                ("Triggers & Automation", "Bolt", "channel-points/triggers-subactions.md")
            ]
        ),
        ["point-settings"] = (
            "Point Settings Guide",
            "MonetizationOn",
            [
                ("Point Currencies", "AccountBalanceWallet", "point-settings/currencies.md"),
                ("Chat Commands", "Chat", "point-settings/commands.md"),
                ("Game Assignment & Sub-Actions", "SportsEsports", "point-settings/game-assignment.md"),
                ("Passive Points", "Schedule", "point-settings/passive-points.md")
            ]
        ),
        ["loyalty-bonuses"] = (
            "Loyalty Bonuses Guide",
            "MilitaryTech",
            [
                ("Twitch Event Bonuses", "Celebration", "loyalty-bonuses/events.md"),
                ("Bonus Claim (!claim)", "ConfirmationNumber", "loyalty-bonuses/bonus-claim.md")
            ]
        ),
        ["game-settings"] = (
            "Game Settings Guide",
            "SportsEsports",
            [
                ("Games Overview", "Gamepad", "game-settings/games-overview.md"),
                ("Costs & Odds", "Tune", "game-settings/costs-rates.md"),
                ("Chat Templates", "Message", "game-settings/chat-templates.md")
            ]
        ),
        ["raid-rewards"] = (
            "Raid Rewards Guide",
            "PeopleAlt",
            [
                ("Outgoing Raid Campaigns", "Campaign", "raid-rewards/campaigns.md"),
                ("Verification & Rules", "Verified", "raid-rewards/verification.md")
            ]
        ),
        ["viewers"] = (
            "Viewers Guide",
            "People",
            [
                ("Viewer Profiles", "Badge", "viewers/search-profiles.md"),
                ("IP Logs & Multi-Accounts", "Fingerprint", "viewers/ip-tracking.md"),
                ("Moderation Actions", "Gavel", "viewers/moderation-actions.md")
            ]
        ),
        ["connected-viewers"] = (
            "Connected Viewers Guide",
            "ConnectWithoutContact",
            [
                ("Active Sessions", "Wifi", "connected-viewers/sessions.md"),
                ("Session Management", "SettingsEthernet", "connected-viewers/management.md")
            ]
        ),
        ["auto-shoutouts"] = (
            "Auto Shoutouts Guide",
            "Campaign",
            [
                ("Overview & Cooldowns", "RecordVoiceOver", "auto-shoutouts/overview.md"),
                ("Clips & AI Shoutouts", "SmartToy", "auto-shoutouts/clips-ai.md"),
                ("Settings & Clip Themes", "SettingsSuggest", "auto-shoutouts/settings.md"),
                ("Commands & Triggers", "Bolt", "auto-shoutouts/commands-triggers.md")
            ]
        ),
        ["known-bots"] = (
            "Known Bots Guide",
            "SmartToy",
            [
                ("Overview", "ListAlt", "known-bots/overview.md"),
                ("Bot Exclusions", "RemoveCircleOutline", "known-bots/exclusions.md")
            ]
        ),
        ["blacklist"] = (
            "Blacklist Guide",
            "Block",
            [
                ("Word Filters & Regex", "Rule", "blacklist/filters.md"),
                ("Penalties & Timeouts", "Timer", "blacklist/actions-timeouts.md"),
                ("Interactive Tester", "Science", "blacklist/filter-tester.md")
            ]
        ),
        ["wheelspin"] = (
            "Wheel Spin Guide",
            "PieChart",
            [
                ("Prize Wheels", "Casino", "wheelspin/management.md"),
                ("Viewer Name Wheel", "PeopleAlt", "wheelspin/viewer-wheel.md"),
                ("Commands & Triggers", "Bolt", "wheelspin/commands-triggers.md")
            ]
        ),
        ["ufoclaw"] = (
            "UFO Claw Guide", "CardGiftcard",
            [
                ("Prize & Viewer Draws", "People", "ufoclaw/draws.md"),
                ("Overlay", "Fullscreen", "ufoclaw/overlay.md"),
                ("Triggers & Variables", "Bolt", "ufoclaw/automation.md")
            ]
        ),
        ["giveaway-settings"] = (
            "Giveaway Settings Guide",
            "CardGiftcard",
            [
                ("Prize & Promotion", "Celebration", "giveaway-settings/prize-details.md"),
                ("Entry Rules & Points", "ConfirmationNumber", "giveaway-settings/entry-rules.md")
            ]
        ),
        ["giveaway-draw"] = (
            "Draw Giveaway Guide",
            "Casino",
            [
                ("Drawing Lifecycle", "PlayArrow", "giveaway-draw/draw-process.md"),
                ("Winner Display & Redraws", "EmojiEvents", "giveaway-draw/winner-verification.md")
            ]
        ),
        ["giveaway-history"] = (
            "Giveaway History Guide",
            "History",
            [
                ("Past Winners Log", "ListAlt", "giveaway-history/winners-log.md"),
                ("Privacy & Contact Info", "Lock", "giveaway-history/privacy-contact.md")
            ]
        ),
        ["giveaway-exclusions"] = (
            "Giveaway Exclusions Guide",
            "PersonOff",
            [
                ("Disqualifications & Cooldowns", "Block", "giveaway-exclusions/disqualifications.md")
            ]
        ),
        ["default-commands"] = (
            "Default Commands Guide",
            "Terminal",
            [
                ("Commands Overview", "ListAlt", "default-commands/overview.md"),
                ("Permissions & Cooldowns", "Security", "default-commands/permissions-cooldowns.md")
            ]
        ),
        ["external-commands"] = (
            "External Commands Guide",
            "Language",
            [
                ("Overview", "Info", "external-commands/overview.md"),
                ("Configuration & Options", "Tune", "external-commands/configuration.md")
            ]
        ),
        ["aliases"] = (
            "Aliases Guide",
            "AltRoute",
            [
                ("Aliases & Shortcuts", "Shortcut", "aliases/command-aliases.md")
            ]
        ),
        ["action-commands"] = (
            "Action Commands Guide",
            "Bolt",
            [
                ("Triggering Actions", "PlayArrow", "action-commands/triggering-actions.md")
            ]
        ),
        ["action-keywords"] = (
            "Keywords Guide",
            "Key",
            [
                ("Chat Keywords", "ChatBubble", "action-keywords/chat-keywords.md")
            ]
        ),
        ["audio-commands"] = (
            "Audio Commands Guide",
            "VolumeUp",
            [
                ("Sound Effects", "GraphicEq", "audio-commands/sound-effects.md")
            ]
        ),
        ["command-cooldowns"] = (
            "Command Cooldowns Guide",
            "Timer",
            [
                ("Cooldown Tracking", "HourglassEmpty", "command-cooldowns/cooldown-tracking.md")
            ]
        ),
        ["manage-actions"] = (
            "Manage Actions Guide",
            "Bolt",
            [
                ("Overview", "Info", "actions/manage-actions.md"),
                ("Triggers & Sub-Actions", "AccountTree", "actions/triggers-subactions.md")
            ]
        ),
        ["manage-timers"] = (
            "Timers Guide",
            "Timer",
            [
                ("Timers", "Schedule", "actions/timers.md")
            ]
        ),
        ["global-variables"] = (
            "Global Variables Guide",
            "Storage",
            [
                ("Variables Reference", "Code", "actions/global-variables.md")
            ]
        ),
        ["action-queues"] = (
            "Queues Guide",
            "Queue",
            [
                ("Queue Management", "FormatListNumbered", "actions/queues.md")
            ]
        ),
        ["action-history"] = (
            "Action History Guide",
            "History",
            [
                ("Execution Diagnostics", "Troubleshoot", "actions/history.md")
            ]
        ),
        ["counters"] = (
            "Counters Guide",
            "Numbers",
            [
                ("Overview & Permissions", "Info", "actions/counters-overview.md"),
                ("Chat & Sub-Actions", "Bolt", "actions/counters-usage.md"),
                ("Overlay Integration", "Layers", "actions/counters-overlays.md")
            ]
        ),
        ["fishing-admin"] = (
            "Manage Fish & Shop Guide",
            "Phishing",
            [
                ("Fish & Shop Management", "Store", "fishing/management.md"),
                ("Sub-Actions & Setup", "AccountTree", "fishing/subactions-setup.md"),
                ("Tournaments & Simulator", "EmojiEvents", "fishing/tournaments-simulator.md")
            ]
        ),
        ["image-processing"] = (
            "Manage Images Guide",
            "Image",
            [
                ("Image Processing", "Collections", "fishing/image-processing.md")
            ]
        ),
        ["fishing-balance"] = (
            "Balance Analysis Guide",
            "Analytics",
            [
                ("Balance & Economy", "QueryStats", "fishing/balance-analysis.md")
            ]
        ),
        ["drop-games"] = (
            "Drop Minigames Guide",
            "SportsEsports",
            [
                ("Overview & Overlays", "Tv", "drop-games/overview.md"),
                ("Parachute Drop", "Paragliding", "drop-games/parachute.md"),
                ("Plinko Bounce", "Casino", "drop-games/plinko.md"),
                ("Balloon Ascent", "Air", "drop-games/balloon.md"),
                ("Curling / Shuffleboard", "SportsHockey", "drop-games/curling.md"),
                ("Golf (Chip & Putt)", "GolfCourse", "drop-games/golf.md"),
                ("Racing", "DirectionsCar", "drop-games/racing.md"),
                ("Themes & Emotes", "Palette", "drop-games/themes.md"),
                ("Triggers & Sub-Actions", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["games-hub"] = (
            "Games & Chat Pacing Guide",
            "SportsEsports",
            [
                ("Overview & Pacing", "Tune", "games-hub/overview.md")
            ]
        ),
        ["parachute-game"] = (
            "Parachute Drop Guide",
            "Paragliding",
            [
                ("Parachute Drop", "Paragliding", "drop-games/parachute.md"),
                ("Overlay & HUD", "Tv", "drop-games/overview.md"),
                ("Triggers & Automation", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["plinko-game"] = (
            "Plinko Bounce Guide",
            "Casino",
            [
                ("Plinko Bounce", "Casino", "drop-games/plinko.md"),
                ("Overlay & HUD", "Tv", "drop-games/overview.md"),
                ("Triggers & Automation", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["balloon-game"] = (
            "Balloon Ascent Guide",
            "Air",
            [
                ("Balloon Ascent", "Air", "drop-games/balloon.md"),
                ("Overlay & HUD", "Tv", "drop-games/overview.md"),
                ("Triggers & Automation", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["curling-game"] = (
            "Curling / Shuffleboard Guide",
            "SportsHockey",
            [
                ("Curling Mechanics", "SportsHockey", "drop-games/curling.md"),
                ("Overlay & HUD", "Tv", "drop-games/overview.md"),
                ("Triggers & Automation", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["golf-game"] = (
            "Golf (Chip & Putt) Guide",
            "GolfCourse",
            [
                ("Golf Mechanics", "GolfCourse", "drop-games/golf.md"),
                ("Overlay & HUD", "Tv", "drop-games/overview.md"),
                ("Triggers & Automation", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["racing-game"] = (
            "Racing & Destruction Derby Guide",
            "DirectionsCar",
            [
                ("Racing & Derby Mechanics", "DirectionsCar", "drop-games/racing.md"),
                ("Overlay & HUD", "Tv", "drop-games/overview.md"),
                ("Triggers & Automation", "Bolt", "drop-games/subactions.md")
            ]
        ),
        ["starship-game"] = (
            "Starship Expedition Guide",
            "RocketLaunch",
            [
                ("Starship Expedition", "RocketLaunch", "starship/overview.md"),
                ("Custom Events", "EditNote", "starship/events.md"),
                ("Triggers & Actions", "Bolt", "starship/automation.md")
            ]
        ),
        ["game-themes"] = (
            "Minigame Themes Guide",
            "Palette",
            [
                ("Themes & Customization", "Palette", "drop-games/themes.md"),
                ("Overlays & Media", "Tv", "drop-games/overview.md")
            ]
        )
    };

    public IReadOnlyCollection<string> TopicIds => _topicDefinitions.Keys;

    public async Task<HelpTopic?> GetTopicAsync(string topicId)
    {
        if (!_topicDefinitions.TryGetValue(topicId, out var def))
        {
            return null;
        }

        var tabs = new List<HelpTabItem>();
        foreach (var (tabTitle, tabIcon, file) in def.Tabs)
        {
            var content = await GetMarkdownFileAsync(file);
            tabs.Add(new HelpTabItem(tabTitle, tabIcon, content));
        }

        return new HelpTopic(topicId, def.Title, def.Icon, tabs);
    }

    public async Task<string> GetMarkdownFileAsync(string relativePath)
    {
        var cleanPath = relativePath.TrimStart('/', '\\').Replace('\\', '/');
        if (_cache.TryGetValue(cleanPath, out var cached))
        {
            return cached;
        }

        try
        {
            var fullPath = Path.Combine(environment.WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"), "help", cleanPath);
            if (File.Exists(fullPath))
            {
                var text = await File.ReadAllTextAsync(fullPath);
                _cache[cleanPath] = text;
                return text;
            }
        }
        catch
        {
            // Fallback gracefully on read errors
        }

        return $"*Documentation file `{cleanPath}` is being prepared.*";
    }
}

