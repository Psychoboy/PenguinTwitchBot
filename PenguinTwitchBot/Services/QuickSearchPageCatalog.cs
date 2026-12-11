using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Services.Games;

namespace PenguinTwitchBot.Services;

public static class QuickSearchPageCatalog
{
    public static IReadOnlyList<QuickSearchResult> BuildPageLinks(
        IFeatureRuntimeCoordinator featureRuntimeCoordinator,
        bool isStreamer)
    {
        var links = new List<QuickSearchResult>
        {
            Page("Raid History", "/raidhistory", "Stream Tools"),
            Page("Music Player", "/musicplayer", "Stream Tools", "music youtube"),
            Page("Music Manager", "/music", "Stream Tools", "music playlist playlists banned cooldown song requests"),
            Page("Banned Songs", "/bannedsongs", "Stream Tools", "music banned song requests"),
            Page("Song Cooldowns", "/songcooldowns", "Stream Tools", "music cooldown song requests"),
            Page("Overlay Editor", "/overlay/editor", "Stream Tools", "overlay"),
            Page("Fireworks Queue", "/overlay/fireworks-queue", "Stream Tools", "overlay fireworks queue"),
            Page("Stream Timer", "/overlay/timer", "Stream Tools", "overlay timer countdown"),
            Page("Stream Credits", "/overlay/credits", "Stream Tools", "overlay credits end screen outro roll"),
            Page("Default Commands", "/commands/default", "Commands", "chat commands"),
            Page("Command Cooldowns", "/commands/cooldowns", "Commands", "cooldown"),
            Page("External Commands", "/commands/external", "Commands", "chat commands"),
            Page("Action Commands", "/actions/commands", "Commands", "actions chat commands"),
            Page("Keywords", "/actions/keywords", "Commands", "chat interactions"),
            Page("Audio Commands", "/actions/audiocommands", "Commands", "chat interactions"),
            Page("Manage Actions", "/actions/manage", "Actions", "automation"),
            Page("Counters", "/actions/counters", "Actions", "counter tally value"),
            Page("Global Variables", "/actions/globalvariables", "Actions", "automation"),
            Page("Action History", "/actions/history", "Actions", "automation"),
            Page("Queues", "/actions/queues", "Actions", "automation"),
            Page("Blacklist", "/blacklist", "Community", "moderation"),
            Page("Viewers", "/community/viewers", "Community"),
            Page("Subscribers", "/community/subscribers", "Community", "subs current past leaderboard months"),
            Page("Connected Viewers", "/community/connected-viewers", "Community", "current users"),
            Page("Auto Shoutouts", "/community/auto-shoutouts", "Community", "shoutouts"),
            Page("Known Bots", "/community/known-bots", "Community"),
            Page("Bot Authentication", "/settings/bot-auth", "Configuration", "auth signin"),
            Page("Bot Settings", "/settings/app", "Configuration", "app settings"),
            Page("Themes", "/settings/themes", "Configuration", "theme custom color dark light mode"),
            Page("Integrations", "/settings/integrations", "Configuration"),
            Page("Websocket Queues", "/settings/websockets", "Configuration", "websocket overlay queue"),
            Page("Raid Rewards", "/settings/raidrewards", "Configuration", "points rewards raid"),
            Page("Media Library", "/tools/media", "Configuration", "media images uploads files"),
            Page("Follower Sync", "/tools/followers", "Configuration", "followers sync resync twitch"),
            Page("Updates & Logs", "/settings/updates", "Configuration", "updates logs"),
            Page("Backups", "/backups", "Configuration"),
            Page("Validation Status", "/validation-status", "Configuration", "validation"),
            Page("Usage Analytics", "/tools/analytics", "Configuration", "analytics usage stats metrics"),
            Page("Channel Points", "/settings/channel-points", "Configuration", "points rewards"),
            Page("Loyalty Bonuses", "/settings/loyalty-bonuses", "Configuration", "points rewards"),
            Page("Point Settings", "/settings/points", "Configuration", "games points rewards"),
            Page("All Games", "/games", "Games", "minigames overlay chat"),
            Page("Raffle Defaults", "/games/raffles", "Games", "chat games raffle points"),
            Page("OBS Connections", "/obs/connections", "Configuration", "obs"),
            Page("Home", "/", "Viewer Pages", "dashboard"),
            Page("Commands (Viewer Page)", "/commands", "Viewer Pages", "chat commands list"),
            Page("Audio Commands (Viewer Page)", "/acommands", "Viewer Pages", "sounds"),
            Page("Song Requests", "/songrequests", "Viewer Pages", "music queue"),
            Page("Leaderboards", "/leaderboards", "Viewer Pages", "points top")
        };

        if (isStreamer)
        {
            links.Add(Page("Announcements", "/settings/announcements", "Configuration", "banner banners announcement notice"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.QuoteSystem))
        {
            links.Add(Page("Quotes", "/quotes", "Viewer Pages", "quote"));
            links.Add(Page("Manage Quotes", "/community/quotes", "Community", "quote edit delete add"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.Alias))
        {
            links.Add(Page("Aliases", "/commands/aliases", "Commands", "chat commands"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.GiveawayFeature))
        {
            links.Add(Page("Viewer Giveaway Page", "/giveaway", "Giveaways", "viewer giveaway public"));
            links.Add(Page("Draw Giveaway", "/giveaway/draw", "Giveaways", "drawing admin control"));
            links.Add(Page("Giveaway Settings", "/giveaway/settings", "Giveaways"));
            links.Add(Page("Giveaway History", "/giveaway/history", "Giveaways"));
            links.Add(Page("Giveaway Exclusions", "/giveaway/exclusions", "Giveaways", "bots exclusions"));
        }

        foreach (var game in GameDescriptorRegistry.All.Where(g => featureRuntimeCoordinator.IsEnabled(g.FeatureKey)))
        {
            links.Add(Page(game.Title, game.SettingsHref, "Games", $"{game.Description} {game.CommandLabel}"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing) || featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames))
        {
            links.Add(Page("Live Games", "/play", "Games", "play minigames fishing starship raffle"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames))
        {
            links.Add(Page("Themes & Assets", "/games/themes", "Games", "themes skins assets"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.AutoTimer))
        {
            links.Add(Page("Action Timers", "/actions/timers", "Actions", "automation timers"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.TTS))
        {
            links.Add(Page("Voices", "/voices", "Configuration", "tts"));
        }

        if (featureRuntimeCoordinator.IsEnabled(FeatureKeys.Fishing))
        {
            links.Add(Page("Manage Fish & Shop", "/fishing/admin", "Fishing Admin", "fishing shop"));
            links.Add(Page("Manage Images", "/fishing/imageprocessing", "Fishing Admin", "fishing images"));
            links.Add(Page("Balance Analysis", "/fishing/balance-analysis", "Fishing Admin", "fishing balance"));
            links.Add(Page("Fishing Leaderboard", "/fishing/leaderboard", "Fishing", "fishing top dex"));
            links.Add(Page("Fishing Tournaments", "/fishing/tournaments", "Fishing", "fishing tournament"));
            links.Add(Page("Fishing Shop", "/fishing/shop", "Fishing", "fishing store"));
            links.Add(Page("Fishing Inventory", "/fishing/inventory", "Fishing", "fishing items loadouts"));
            links.Add(Page("Fishing Help Guide", "/fishing/help", "Fishing", "fishing guide"));
        }

        return links;
    }

    private static QuickSearchResult Page(string title, string href, string group, string? extraTerms = null)
    {
        var searchText = string.IsNullOrWhiteSpace(extraTerms)
            ? $"{title} {group} {href}"
            : $"{title} {group} {href} {extraTerms}";

        return new QuickSearchResult(
            Title: title,
            Href: href,
            Icon: string.Empty,
            Category: "Pages",
            ResultType: QuickSearchResultType.Page,
            Subtitle: group,
            SearchText: searchText);
    }
}
