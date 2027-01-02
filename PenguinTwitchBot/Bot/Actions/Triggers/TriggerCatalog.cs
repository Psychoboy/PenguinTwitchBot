using PenguinTwitchBot.Bot.Overlay.TwitchVotes;
using System.Text.Json;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;

namespace PenguinTwitchBot.Bot.Actions.Triggers
{
    public record TriggerCategoryInfo(
        string Id,
        string Name,
        string Description,
        string Icon,
        string Color,
        int Order
    );

    public class TriggerItemInfo
    {
        public string Id { get; init; } = string.Empty;
        public TriggerTypes Type { get; init; }
        public string CategoryId { get; init; } = string.Empty;
        public string CategoryName { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string Icon { get; init; } = string.Empty;
        public string Color { get; init; } = "Default";
        public string? FeatureKey { get; init; }

        // For DefaultCommand triggers
        public string? DefaultCommandName { get; init; }
        public string? DefaultCommandEventType { get; init; }

        // For TwitchEvent triggers
        public string? TwitchEventName { get; init; }
    }

    public static class TriggerCatalog
    {
        public static readonly List<TriggerCategoryInfo> Categories = new()
        {
            new(
                Id: "twitch",
                Name: "Twitch & Stream",
                Description: "Follows, subs, cheers, raids, channel points, ads, and stream status",
                Icon: "LiveTv",
                Color: "Secondary",
                Order: 1
            ),
            new(
                Id: "minigames",
                Name: "Minigames",
                Description: "Parachute drop, plinko, balloon, golf, racing, Platforms Roulette, starship, UFO claw, defuse, wheel spin, and heist",
                Icon: "SportsEsports",
                Color: "Success",
                Order: 2
            ),
            new(
                Id: "gambling",
                Name: "Gambling & Points",
                Description: "Gamble, slots, dice rolls, and steal commands",
                Icon: "Casino",
                Color: "Warning",
                Order: 3
            ),
            new(
                Id: "fishing",
                Name: "Fishing",
                Description: "Fish catches, tournaments, gear durability breaks, and accidents",
                Icon: "Phishing",
                Color: "Info",
                Order: 4
            ),
            new(
                Id: "chat-commands",
                Name: "Chat & Commands",
                Description: "Custom chat commands and keyword detection in chat",
                Icon: "Terminal",
                Color: "Primary",
                Order: 5
            ),
            new(
                Id: "counters",
                Name: "Counters & Utilities",
                Description: "Built-in death counter events (custom generic counters trigger via Chat Commands)",
                Icon: "Numbers",
                Color: "Default",
                Order: 6
            ),
            new(
                Id: "timers",
                Name: "Timers & Schedules",
                Description: "Recurring interval and scheduled timer triggers",
                Icon: "Timer",
                Color: "Info",
                Order: 7
            ),
            new(
                Id: "media",
                Name: "Media & Audio",
                Description: "Banned song requests and music events",
                Icon: "MusicNote",
                Color: "Error",
                Order: 8
            ),
            new(
                Id: "general",
                Name: "General & Manual",
                Description: "Manual triggers fired from the UI, stream deck, or API",
                Icon: "TouchApp",
                Color: "Default",
                Order: 9
            )
        };

        public static readonly List<TriggerItemInfo> AllTriggers = new()
        {
            // === Twitch & Stream ===
            new()
            {
                Id = "twitch-channelfollow",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Follow",
                Description = "Triggers when someone follows the channel",
                Icon = "PersonAdd",
                Color = "Secondary",
                TwitchEventName = "ChannelFollow"
            },
            new()
            {
                Id = "twitch-channelcheer",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Cheer",
                Description = "Triggers when someone cheers bits in chat",
                Icon = "Diamond",
                Color = "Secondary",
                TwitchEventName = "ChannelCheer"
            },
            new()
            {
                Id = "twitch-channelsubscribe",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Subscribe",
                Description = "Triggers when someone subscribes for the first time",
                Icon = "Star",
                Color = "Secondary",
                TwitchEventName = "ChannelSubscribe"
            },
            new()
            {
                Id = "twitch-channelsubscriptionmessage",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Subscription Renewal (Resub)",
                Description = "Triggers when someone renews their subscription",
                Icon = "Stars",
                Color = "Secondary",
                TwitchEventName = "ChannelSubscriptionMessage"
            },
            new()
            {
                Id = "twitch-channelsubscriptiongift",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Subscription Gift",
                Description = "Triggers when someone gifts subscriptions",
                Icon = "CardGiftcard",
                Color = "Secondary",
                TwitchEventName = "ChannelSubscriptionGift"
            },
            new()
            {
                Id = "twitch-channelsubscriptionend",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Subscription End",
                Description = "Triggers when a subscription expires",
                Icon = "StarBorder",
                Color = "Secondary",
                TwitchEventName = "ChannelSubscriptionEnd"
            },
            new()
            {
                Id = "twitch-channelpointscustomrewardredemptionadd",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Point Redemption",
                Description = "Triggers when someone redeems a channel point reward",
                Icon = "Loyalty",
                Color = "Secondary",
                TwitchEventName = "ChannelPointsCustomRewardRedemptionAdd"
            },
            new()
            {
                Id = "twitch-channelraid",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Raid",
                Description = "Triggers when the channel is raided by another streamer",
                Icon = "GroupAdd",
                Color = "Secondary",
                TwitchEventName = "ChannelRaid"
            },
            new()
            {
                Id = "twitch-streamonline",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Stream Online",
                Description = "Triggers when the stream goes live",
                Icon = "PlayCircle",
                Color = "Secondary",
                TwitchEventName = "StreamOnline"
            },
            new()
            {
                Id = "twitch-streamoffline",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Stream Offline",
                Description = "Triggers when the stream ends",
                Icon = "StopCircle",
                Color = "Secondary",
                TwitchEventName = "StreamOffline"
            },
            new()
            {
                Id = "twitch-channelban",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Ban",
                Description = "Triggers when someone is banned from chat",
                Icon = "Block",
                Color = "Secondary",
                TwitchEventName = "ChannelBan"
            },
            new()
            {
                Id = "twitch-channelunban",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Channel Unban",
                Description = "Triggers when someone is unbanned from chat",
                Icon = "CheckCircle",
                Color = "Secondary",
                TwitchEventName = "ChannelUnban"
            },
            new()
            {
                Id = "twitch-channeladbreakbegin",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Ad Break Begin",
                Description = "Triggers when a commercial ad break starts",
                Icon = "Campaign",
                Color = "Secondary",
                TwitchEventName = "ChannelAdBreakBegin"
            },
            new()
            {
                Id = "twitch-channelpollbegin",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Poll Started",
                Description = "Triggers when a Twitch poll starts",
                Icon = "Poll",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PollBegin
            },
            new()
            {
                Id = "twitch-channelpollendingsoon",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Poll Ending Soon",
                Description = "Triggers a set number of seconds before a Twitch poll closes",
                Icon = "Timer",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PollEndingSoon
            },
            new()
            {
                Id = "twitch-channelpollleadchanged",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Poll Lead Changed",
                Description = "Triggers when another choice takes the lead in a Twitch poll",
                Icon = "TrendingUp",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PollLeadChanged
            },
            new()
            {
                Id = "twitch-channelpollend",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Poll Ended",
                Description = "Triggers when a Twitch poll ends",
                Icon = "Poll",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PollEnd
            },
            new()
            {
                Id = "twitch-channelpredictionbegin",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Prediction Started",
                Description = "Triggers when a Twitch prediction starts",
                Icon = "Casino",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PredictionBegin
            },
            new()
            {
                Id = "twitch-channelpredictionendingsoon",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Prediction Ending Soon",
                Description = "Triggers a set number of seconds before a Twitch prediction locks",
                Icon = "Timer",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PredictionEndingSoon
            },
            new()
            {
                Id = "twitch-channelpredictionleadchanged",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Prediction Lead Changed",
                Description = "Triggers when another outcome takes the lead in a Twitch prediction",
                Icon = "TrendingUp",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PredictionLeadChanged
            },
            new()
            {
                Id = "twitch-channelpredictionlock",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Prediction Locked",
                Description = "Triggers when a Twitch prediction stops taking entries",
                Icon = "Lock",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PredictionLock
            },
            new()
            {
                Id = "twitch-channelpredictionend",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Prediction Ended",
                Description = "Triggers when a Twitch prediction is resolved or cancelled",
                Icon = "Casino",
                Color = "Secondary",
                TwitchEventName = TwitchVoteEvents.PredictionEnd
            },
            new()
            {
                Id = "twitch-channelbitsuse",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Bits Use (Power-ups)",
                Description = "Triggers when someone uses bits, celebrations, or power-ups",
                Icon = "Bolt",
                Color = "Secondary",
                TwitchEventName = "ChannelBitsUse"
            },
            new()
            {
                Id = "twitch-channelcustompowerupredemptionadd",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Custom Power-up Redemption",
                Description = "Triggers when someone redeems one of your custom Power-ups",
                Icon = "Bolt",
                Color = "Secondary",
                TwitchEventName = "ChannelCustomPowerUpRedemptionAdd"
            },
            new()
            {
                Id = "twitch-channelchatnotification",
                Type = TriggerTypes.TwitchEvent,
                CategoryId = "twitch",
                CategoryName = "Twitch & Stream",
                DisplayName = "Chat Notification",
                Description = "Triggers on chat system notices (sub, resub, raid, streak, announcements)",
                Icon = "Notifications",
                Color = "Secondary",
                TwitchEventName = "ChannelChatNotification"
            },

            // === Minigames ===
            new()
            {
                Id = "parachute-bullseye",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Parachute Drop - Bullseye",
                Description = "Triggers when a parachute droplet hits the exact center bullseye",
                Icon = "Adjust",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "drop",
                DefaultCommandEventType = DefaultCommandEventTypes.ParachuteBullseye
            },
            new()
            {
                Id = "parachute-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Parachute Drop - Win",
                Description = "Triggers when a parachute droplet lands on a winning zone",
                Icon = "EmojiEvents",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "drop",
                DefaultCommandEventType = DefaultCommandEventTypes.ParachuteWin
            },
            new()
            {
                Id = "parachute-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Parachute Drop - Missed (Lose)",
                Description = "Triggers when a parachute droplet misses the landing zone",
                Icon = "Cancel",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "drop",
                DefaultCommandEventType = DefaultCommandEventTypes.ParachuteLose
            },
            new()
            {
                Id = "parachute-start",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Parachute Drop - Round Started",
                Description = "Triggers when a timed parachute session/round actually starts",
                Icon = "PlayCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "drop",
                DefaultCommandEventType = DefaultCommandEventTypes.ParachuteStart
            },
            new()
            {
                Id = "parachute-end",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Parachute Drop - Round Ended",
                Description = "Triggers when a timed parachute session/round concludes",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "drop",
                DefaultCommandEventType = DefaultCommandEventTypes.ParachuteEnd
            },
            new()
            {
                Id = "parachute-rocket-kill",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Parachute Drop - Rocket Kill",
                Description = "Triggers when a rocket destroys a player's parachute, sending them into a free-fall crash",
                Icon = "RocketLaunch",
                Color = "Error",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "drop",
                DefaultCommandEventType = DefaultCommandEventTypes.ParachuteRocketKill
            },
            new()
            {
                Id = "plinko-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Plinko - Win",
                Description = "Triggers when a plinko puck lands in a winning multiplier bucket",
                Icon = "Casino",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "plinko",
                DefaultCommandEventType = DefaultCommandEventTypes.PlinkoWin
            },
            new()
            {
                Id = "plinko-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Plinko - Lose",
                Description = "Triggers when a plinko puck lands in a losing bucket",
                Icon = "Cancel",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "plinko",
                DefaultCommandEventType = DefaultCommandEventTypes.PlinkoLose
            },
            new()
            {
                Id = "plinko-start",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Plinko - Round Started",
                Description = "Triggers when a timed plinko session/round actually starts",
                Icon = "PlayCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "plinko",
                DefaultCommandEventType = DefaultCommandEventTypes.PlinkoStart
            },
            new()
            {
                Id = "plinko-end",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Plinko - Round Ended",
                Description = "Triggers when a timed plinko session/round concludes",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "plinko",
                DefaultCommandEventType = DefaultCommandEventTypes.PlinkoEnd
            },
            new()
            {
                Id = "balloon-bullseye",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Balloon Ascent - Bullseye",
                Description = "Triggers when a balloon reaches the center bullseye of the sky arch",
                Icon = "GpsFixed",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "balloon",
                DefaultCommandEventType = DefaultCommandEventTypes.BalloonBullseye
            },
            new()
            {
                Id = "balloon-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Balloon Ascent - Win",
                Description = "Triggers when a balloon reaches the sky arch target zone",
                Icon = "Celebration",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "balloon",
                DefaultCommandEventType = DefaultCommandEventTypes.BalloonWin
            },
            new()
            {
                Id = "balloon-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Balloon Ascent - Miss",
                Description = "Triggers when a balloon misses the sky arch target zone",
                Icon = "Cancel",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "balloon",
                DefaultCommandEventType = DefaultCommandEventTypes.BalloonLose
            },
            new()
            {
                Id = "balloon-pop",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Balloon Ascent - Popped",
                Description = "Triggers when a balloon is popped mid-air by falling hazards",
                Icon = "Dangerous",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "balloon",
                DefaultCommandEventType = DefaultCommandEventTypes.BalloonPop
            },
            new()
            {
                Id = "balloon-start",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Balloon Ascent - Round Started",
                Description = "Triggers when a timed balloon ascent session starts",
                Icon = "PlayCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "balloon",
                DefaultCommandEventType = DefaultCommandEventTypes.BalloonStart
            },
            new()
            {
                Id = "balloon-end",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Balloon Ascent - Round Ended",
                Description = "Triggers when a timed balloon ascent session concludes",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "balloon",
                DefaultCommandEventType = DefaultCommandEventTypes.BalloonEnd
            },
            new()
            {
                Id = "platform-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Platforms Roulette - Survived",
                Description = "Triggers for each player whose platform is the last one standing",
                Icon = "EmojiEvents",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "platform",
                DefaultCommandEventType = DefaultCommandEventTypes.PlatformWin
            },
            new()
            {
                Id = "platform-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Platforms Roulette - Fell",
                Description = "Triggers for each player whose platform drops",
                Icon = "Cancel",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "platform",
                DefaultCommandEventType = DefaultCommandEventTypes.PlatformLose
            },
            new()
            {
                Id = "platform-start",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Platforms Roulette - Round Started",
                Description = "Triggers when a Platforms Roulette round opens for joining",
                Icon = "PlayCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "platform",
                DefaultCommandEventType = DefaultCommandEventTypes.PlatformStart
            },
            new()
            {
                Id = "platform-end",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Platforms Roulette - Round Ended",
                Description = "Triggers when a Platforms Roulette round finishes or is stopped",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "platform",
                DefaultCommandEventType = DefaultCommandEventTypes.PlatformEnd
            },
            new()
            {
                Id = "golf-holeinone",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Golf - Sunk in Cup / Hole-in-One",
                Description = "Triggers when a golf shot is sunk directly into the cup (100 base score)",
                Icon = "GolfCourse",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "golf",
                DefaultCommandEventType = DefaultCommandEventTypes.GolfBullseye
            },
            new()
            {
                Id = "golf-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Golf - On the Green (Win)",
                Description = "Triggers when a golf ball rests on the putting green or is sunk in the cup",
                Icon = "Flag",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "golf",
                DefaultCommandEventType = DefaultCommandEventTypes.GolfWin
            },
            new()
            {
                Id = "golf-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Golf - Off the Green (Miss)",
                Description = "Triggers when a golf ball misses the putting green (short or overshot)",
                Icon = "Cancel",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "golf",
                DefaultCommandEventType = DefaultCommandEventTypes.GolfLose
            },
            new()
            {
                Id = "golf-start",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Golf - Round Started",
                Description = "Triggers when a timed golf session starts",
                Icon = "PlayCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "golf",
                DefaultCommandEventType = DefaultCommandEventTypes.GolfStart
            },
            new()
            {
                Id = "golf-end",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Golf - Round Ended",
                Description = "Triggers when a timed golf session concludes",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "golf",
                DefaultCommandEventType = DefaultCommandEventTypes.GolfEnd
            },
            new()
            {
                Id = "racing-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - 1st Place (Win)",
                Description = "Triggers when a racer finishes in 1st place in a Grand Prix or wins a Destruction Derby",
                Icon = "EmojiEvents",
                Color = "Warning",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingWin
            },
            new()
            {
                Id = "racing-podium",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Podium Finish (Top 3)",
                Description = "Triggers when a racer finishes in 1st, 2nd, or 3rd place on the podium",
                Icon = "WorkspacePremium",
                Color = "Primary",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingPodium
            },
            new()
            {
                Id = "racing-complete",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Race Match Concluded (Final Results)",
                Description = "Triggers once when the entire race or championship final concludes, providing podium results, winner, and match stats",
                Icon = "SportsScore",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingComplete
            },
            new()
            {
                Id = "racing-end",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Racer Finished (Individual Finish)",
                Description = "Triggers for each individual racer as they cross the finish line; supports placement, game mode, and outcome filters",
                Icon = "Flag",
                Color = "Info",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingEnd
            },
            new()
            {
                Id = "racing-derby-knockout",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Derby Knockout",
                Description = "Triggers when a racer delivers a knockout blow that totals an opponent in Destruction Derby or Combat mode",
                Icon = "LocalFireDepartment",
                Color = "Error",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingDerbyKnockout
            },
            new()
            {
                Id = "racing-wreck",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Crash / Wreck",
                Description = "Triggers when a racer spins out, crashes into obstacles, or gets wrecked",
                Icon = "CarCrash",
                Color = "Error",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingWreck
            },
            new()
            {
                Id = "racing-start",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Race Started (Green Flag)",
                Description = "Triggers when the green flag drops and racers launch off the starting grid",
                Icon = "PlayCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingStart
            },
            new()
            {
                Id = "racing-lobby-opened",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Lobby Opened",
                Description = "Triggers when a new racing lobby opens for chatters to join via !race",
                Icon = "GroupAdd",
                Color = "Info",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "race",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingLobbyOpened
            },
            new()
            {
                Id = "racing-timetrial",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Racing - Time Trial Completed",
                Description = "Triggers when a solo driver completes a time trial sprint",
                Icon = "Timer",
                Color = "Info",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "timetrial",
                DefaultCommandEventType = DefaultCommandEventTypes.RacingTimeTrialComplete
            },
            new()
            {
                Id = "starship-boarding-opened",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Boarding Opened",
                Description = "Triggers when the crew boarding window opens",
                Icon = "GroupAdd",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipBoardingOpened
            },
            new()
            {
                Id = "starship-crew-joined",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Crew Joined",
                Description = "Triggers when a viewer joins the crew before launch",
                Icon = "PersonAdd",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipCrewJoined
            },
            new()
            {
                Id = "starship-event-opened",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Event Opened",
                Description = "Triggers when a crew event opens for voting",
                Icon = "HowToVote",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipEventOpened
            },
            new()
            {
                Id = "starship-event-resolved",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Event Resolved",
                Description = "Triggers when a crew vote resolves",
                Icon = "DoneAll",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipEventResolved
            },
            new()
            {
                Id = "starship-event-step-advanced",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Event Step Advanced",
                Description = "Triggers when a multi-step crew event moves to its next step (for example after a scan or securing the area)",
                Icon = "SkipNext",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipEventStepAdvanced
            },
            new()
            {
                Id = "starship-event-succeeded",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Event Succeeded",
                Description = "Triggers when a crew event's outcome roll succeeds, even with point rewards disabled",
                Icon = "CheckCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipEventSucceeded
            },
            new()
            {
                Id = "starship-event-failed",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Event Failed",
                Description = "Triggers when a crew event's outcome roll fails, even without point losses",
                Icon = "ReportProblem",
                Color = "Warning",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipEventFailed
            },
            new()
            {
                Id = "starship-voyage-ended",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Voyage Ended",
                Description = "Triggers when a voyage returns or is aborted",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipVoyageEnded
            },
            new()
            {
                Id = "starship-crew-roles-changed",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Crew Roles Changed",
                Description = "Triggers once when crew roles are assigned, handed off or cleared, including changes made by a moderator",
                Icon = "Groups",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipCrewRolesChanged
            },
            new()
            {
                Id = "starship-crew-reward-banked",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Crew Reward Banked",
                Description = "Triggers once when a crew member's station payout is settled",
                Icon = "AccountBalance",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipCrewRewardBanked
            },
            new()
            {
                Id = "starship-risk-succeeded",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Risk Succeeded",
                Description = "Triggers for a crew member who succeeds at a confirmed risky action (only events that offer a risky choice)",
                Icon = "CheckCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipRiskSucceeded
            },
            new()
            {
                Id = "starship-risk-failed",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Starship Expedition - Risk Failed",
                Description = "Triggers for a crew member who fails a confirmed risky action (only events that offer a risky choice)",
                Icon = "Warning",
                Color = "Warning",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "starship",
                DefaultCommandEventType = DefaultCommandEventTypes.StarshipRiskFailed
            },
            new()
            {
                Id = "defuse-success",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Defuse - Success",
                Description = "Triggers when a user successfully defuses the bomb",
                Icon = "CheckCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.Defuse,
                DefaultCommandName = "defuse",
                DefaultCommandEventType = DefaultCommandEventTypes.DefuseSuccess
            },
            new()
            {
                Id = "defuse-failure",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Defuse - Failure (Boom)",
                Description = "Triggers when the bomb defusal fails and explodes",
                Icon = "Dangerous",
                Color = "Success",
                FeatureKey = FeatureKeys.Defuse,
                DefaultCommandName = "defuse",
                DefaultCommandEventType = DefaultCommandEventTypes.DefuseFailure
            },
            new()
            {
                Id = "wheelspin-result",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Wheel Spin - Result",
                Description = "Triggers when the wheel finishes spinning and awards an outcome",
                Icon = "ChangeCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.WheeledGame,
                DefaultCommandName = "spinwheel",
                DefaultCommandEventType = DefaultCommandEventTypes.WheelSpinResult
            },
            new()
            {
                Id = "ufoclaw-result", Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames", CategoryName = "Minigames",
                DisplayName = "UFO Claw - Result", Description = "Triggers once when the claw reveals its selected prize or viewer",
                Icon = "CardGiftcard", Color = "Success", FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "joinclaw", DefaultCommandEventType = DefaultCommandEventTypes.UfoClawResult
            },
            new()
            {
                Id = "heist-started",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Bank Heist - Started",
                Description = "Triggers when a new bank heist entry starts",
                Icon = "Security",
                Color = "Success",
                FeatureKey = FeatureKeys.Heist,
                DefaultCommandName = "heist",
                DefaultCommandEventType = DefaultCommandEventTypes.HeistStarted
            },
            new()
            {
                Id = "heist-survived",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Bank Heist - User Survived",
                Description = "Triggers when a participant survives the heist with loot",
                Icon = "SentimentVerySatisfied",
                Color = "Success",
                FeatureKey = FeatureKeys.Heist,
                DefaultCommandName = "heist",
                DefaultCommandEventType = DefaultCommandEventTypes.HeistUserSurvived
            },
            new()
            {
                Id = "heist-caught",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Bank Heist - User Caught",
                Description = "Triggers when a participant gets caught by the police",
                Icon = "SentimentDissatisfied",
                Color = "Success",
                FeatureKey = FeatureKeys.Heist,
                DefaultCommandName = "heist",
                DefaultCommandEventType = DefaultCommandEventTypes.HeistUserCaught
            },
            new()
            {
                Id = "heist-ended",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Bank Heist - Ended",
                Description = "Triggers when the bank heist concludes and results are tallied",
                Icon = "Flag",
                Color = "Success",
                FeatureKey = FeatureKeys.Heist,
                DefaultCommandName = "heist",
                DefaultCommandEventType = DefaultCommandEventTypes.HeistEnded
            },

            // === Gambling & Points ===
            new()
            {
                Id = "gamble-jackpot",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Gamble - Jackpot Win",
                Description = "Triggers when a user hits the jackpot on !gamble",
                Icon = "MonetizationOn",
                Color = "Warning",
                FeatureKey = FeatureKeys.Gamble,
                DefaultCommandName = "gamble",
                DefaultCommandEventType = DefaultCommandEventTypes.GambleJackpotWin
            },
            new()
            {
                Id = "gamble-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Gamble - Win",
                Description = "Triggers on a regular winning !gamble roll",
                Icon = "ThumbUp",
                Color = "Warning",
                FeatureKey = FeatureKeys.Gamble,
                DefaultCommandName = "gamble",
                DefaultCommandEventType = DefaultCommandEventTypes.GambleWin
            },
            new()
            {
                Id = "gamble-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Gamble - Lose",
                Description = "Triggers on a losing !gamble roll",
                Icon = "ThumbDown",
                Color = "Warning",
                FeatureKey = FeatureKeys.Gamble,
                DefaultCommandName = "gamble",
                DefaultCommandEventType = DefaultCommandEventTypes.GambleLose
            },
            new()
            {
                Id = "roulette-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Roulette - Win",
                Description = "Triggers when a valid !roulette bet wins",
                Icon = "ThumbUp",
                Color = "Warning",
                FeatureKey = FeatureKeys.Roulette,
                DefaultCommandName = "roulette",
                DefaultCommandEventType = DefaultCommandEventTypes.RouletteWin
            },
            new()
            {
                Id = "roulette-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Roulette - Lose",
                Description = "Triggers when a valid !roulette bet loses",
                Icon = "ThumbDown",
                Color = "Warning",
                FeatureKey = FeatureKeys.Roulette,
                DefaultCommandName = "roulette",
                DefaultCommandEventType = DefaultCommandEventTypes.RouletteLose
            },
            new()
            {
                Id = "ffa-win",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "FFA - Winner",
                Description = "Triggers when the free-for-all selects and pays its winner",
                Icon = "EmojiEvents",
                Color = "Success",
                FeatureKey = FeatureKeys.FFA,
                DefaultCommandName = "ffa",
                DefaultCommandEventType = DefaultCommandEventTypes.FfaWin
            },
            new()
            {
                Id = "slots-3ofakind",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Slots - 3 of a Kind",
                Description = "Triggers when 3 matching symbols line up in !slots",
                Icon = "Filter3",
                Color = "Warning",
                FeatureKey = FeatureKeys.Slots,
                DefaultCommandName = "slot",
                DefaultCommandEventType = DefaultCommandEventTypes.SlotsThreeOfAKind
            },
            new()
            {
                Id = "slots-2ofakind",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Slots - 2 of a Kind",
                Description = "Triggers when 2 matching symbols line up in !slots",
                Icon = "Filter2",
                Color = "Warning",
                FeatureKey = FeatureKeys.Slots,
                DefaultCommandName = "slot",
                DefaultCommandEventType = DefaultCommandEventTypes.SlotsTwoOfAKind
            },
            new()
            {
                Id = "slots-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Slots - Lose",
                Description = "Triggers on a losing spin in !slots",
                Icon = "Cancel",
                Color = "Warning",
                FeatureKey = FeatureKeys.Slots,
                DefaultCommandName = "slot",
                DefaultCommandEventType = DefaultCommandEventTypes.SlotsLose
            },
            new()
            {
                Id = "roll-doubles",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Dice Roll - Doubles",
                Description = "Triggers when matching numbers are rolled in !roll",
                Icon = "Casino",
                Color = "Warning",
                FeatureKey = FeatureKeys.Roll,
                DefaultCommandName = "roll",
                DefaultCommandEventType = DefaultCommandEventTypes.RollDoubles
            },
            new()
            {
                Id = "roll-snakeeyes",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Dice Roll - Snake Eyes (Double 1s)",
                Description = "Triggers when double 1s are rolled in !roll",
                Icon = "Filter1",
                Color = "Warning",
                FeatureKey = FeatureKeys.Roll,
                DefaultCommandName = "roll",
                DefaultCommandEventType = DefaultCommandEventTypes.RollSnakeEyes
            },
            new()
            {
                Id = "roll-boxcars",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Dice Roll - Boxcars (Double 6s)",
                Description = "Triggers when double 6s are rolled in !roll",
                Icon = "Filter6",
                Color = "Warning",
                FeatureKey = FeatureKeys.Roll,
                DefaultCommandName = "roll",
                DefaultCommandEventType = DefaultCommandEventTypes.RollBoxcars
            },
            new()
            {
                Id = "roll-lose",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Dice Roll - Lose",
                Description = "Triggers on a losing roll in !roll",
                Icon = "Cancel",
                Color = "Warning",
                FeatureKey = FeatureKeys.Roll,
                DefaultCommandName = "roll",
                DefaultCommandEventType = DefaultCommandEventTypes.RollLose
            },
            new()
            {
                Id = "steal-success",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Steal - Success",
                Description = "Triggers when a user successfully steals points from another user",
                Icon = "Paid",
                Color = "Warning",
                FeatureKey = FeatureKeys.Steal,
                DefaultCommandName = "steal",
                DefaultCommandEventType = DefaultCommandEventTypes.StealSuccess
            },
            new()
            {
                Id = "steal-failed",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Steal - Failed",
                Description = "Triggers when a steal attempt fails and points are lost",
                Icon = "HighlightOff",
                Color = "Warning",
                FeatureKey = FeatureKeys.Steal,
                DefaultCommandName = "steal",
                DefaultCommandEventType = DefaultCommandEventTypes.StealFailed
            },
            new()
            {
                Id = "steal-topoor",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "gambling",
                CategoryName = "Gambling & Points",
                DisplayName = "Steal - Target Too Poor",
                Description = "Triggers when the target user doesn't have enough points to steal",
                Icon = "MoneyOff",
                Color = "Warning",
                FeatureKey = FeatureKeys.Steal,
                DefaultCommandName = "steal",
                DefaultCommandEventType = DefaultCommandEventTypes.StealToPoor
            },

            new()
            {
                Id = "game-personal-best",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Overlay Games - New Personal Best",
                Description = "Triggers when a player beats their own best in an overlay game. Their first play is not a best to beat",
                Icon = "Star",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "gamestats",
                DefaultCommandEventType = DefaultCommandEventTypes.GamePersonalBest
            },
            new()
            {
                Id = "game-channel-record",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Overlay Games - New Channel Record",
                Description = "Triggers when a player beats the best result anyone has had in an overlay game",
                Icon = "WorkspacePremium",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "gamestats",
                DefaultCommandEventType = DefaultCommandEventTypes.GameChannelRecord
            },
            new()
            {
                Id = "game-night-ended",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "minigames",
                CategoryName = "Minigames",
                DisplayName = "Game Night - Ended",
                Description = "Triggers when a game night ends, with the winners and final standings",
                Icon = "FlagCircle",
                Color = "Success",
                FeatureKey = FeatureKeys.DropGames,
                DefaultCommandName = "gamenight",
                DefaultCommandEventType = DefaultCommandEventTypes.GameNightEnded
            },

            // === Fishing ===
            new()
            {
                Id = "fishing-goal-completed",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Fishing Goal Completed",
                Description = "Triggers when a player finishes one of the fishing goals",
                Icon = "CheckCircle",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing,
                DefaultCommandName = "fishgoals",
                DefaultCommandEventType = DefaultCommandEventTypes.FishingGoalCompleted
            },
            new()
            {
                Id = "fishing-channel-goal",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Channel Goal Reached",
                Description = "Triggers when everyone together fills the channel fishing goal",
                Icon = "Flag",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing,
                DefaultCommandName = "fishgoals",
                DefaultCommandEventType = DefaultCommandEventTypes.FishingChannelGoalReached
            },
            new()
            {
                Id = "fishing-season-ended",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Fishing Season Ended",
                Description = "Triggers when a fishing season is ended, with the top three players",
                Icon = "EmojiEvents",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing,
                DefaultCommandName = "fishstats",
                DefaultCommandEventType = DefaultCommandEventTypes.FishingSeasonEnded
            },
            new()
            {
                Id = "fishing-fishcatch",
                Type = TriggerTypes.FishCatch,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Fish Caught",
                Description = "Triggers whenever a fish is caught, with optional filters for fish, category, rarity, lucky casts, stars, weight, or tournament eligibility",
                Icon = "Phishing",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing
            },
            new()
            {
                Id = "fishing-tournamentcatch",
                Type = TriggerTypes.FishingTournamentCatch,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Tournament Eligible Catch",
                Description = "Triggers when a caught fish matches active tournament eligibility or qualifying place",
                Icon = "EmojiEvents",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing
            },
            new()
            {
                Id = "fishing-tournamentstart",
                Type = TriggerTypes.FishingTournamentStart,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Tournament Start",
                Description = "Triggers when a fishing tournament starts",
                Icon = "PlayCircle",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing
            },
            new()
            {
                Id = "fishing-tournamentend",
                Type = TriggerTypes.FishingTournamentEnd,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Tournament End",
                Description = "Triggers when a fishing tournament ends and winners are settled",
                Icon = "FlagCircle",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing
            },
            new()
            {
                Id = "fishing-itembroken",
                Type = TriggerTypes.FishingItemBroken,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Fishing Item Broken",
                Description = "Triggers when an equipped fishing rod, line, reel, tackle box, or net breaks (durability reaches 0)",
                Icon = "BrokenImage",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing
            },
            new()
            {
                Id = "fishing-accident",
                Type = TriggerTypes.FishingAccident,
                CategoryId = "fishing",
                CategoryName = "Fishing",
                DisplayName = "Fishing Accident",
                Description = "Triggers when an accident occurs while fishing (line snap, rod break, reel jam, tackle box lost, net broken)",
                Icon = "WarningAmber",
                Color = "Info",
                FeatureKey = FeatureKeys.Fishing
            },

            // === Chat & Commands ===
            new()
            {
                Id = "chat-command",
                Type = TriggerTypes.Command,
                CategoryId = "chat-commands",
                CategoryName = "Chat & Commands",
                DisplayName = "Chat Command",
                Description = "Triggers when a custom chat command is used (e.g. !hello)",
                Icon = "Terminal",
                Color = "Primary"
            },
            new()
            {
                Id = "chat-keyword",
                Type = TriggerTypes.Keyword,
                CategoryId = "chat-commands",
                CategoryName = "Chat & Commands",
                DisplayName = "Chat Keyword",
                Description = "Triggers when a keyword or pattern is detected in chat messages",
                Icon = "SearchOff",
                Color = "Primary"
            },
            new()
            {
                Id = "emote-combo", Type = TriggerTypes.DefaultCommand,
                CategoryId = "chat-commands", CategoryName = "Chat & Commands",
                DisplayName = "Emote Combo",
                Description = "Triggers when chat starts an emote combo and again at each combo level set on the Emote Effects page",
                Icon = "AutoAwesome", Color = "Primary", FeatureKey = FeatureKeys.EmoteEffects,
                DefaultCommandName = Overlay.EmoteEffects.EmoteEffectsService.ComboCommandName,
                DefaultCommandEventType = DefaultCommandEventTypes.EmoteCombo
            },
            new()
            {
                Id = "shoutout-sent", Type = TriggerTypes.DefaultCommand,
                CategoryId = "chat-commands", CategoryName = "Chat & Commands",
                DisplayName = "Shoutout",
                Description = "Triggers after the bot shouts someone out, from !so, !shoutout or an auto shoutout",
                Icon = "Campaign", Color = "Primary",
                DefaultCommandName = Commands.Misc.ShoutoutSystem.TriggerCommandName,
                DefaultCommandEventType = DefaultCommandEventTypes.ShoutoutSent
            },

            // === Counters & Utilities ===
            new()
            {
                Id = "death-incremented",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "counters",
                CategoryName = "Counters & Utilities",
                DisplayName = "Death Counter (!death) - Added (+)",
                Description = "Triggers when the death counter is incremented for the current game",
                Icon = "AddCircle",
                Color = "Default",
                FeatureKey = FeatureKeys.DeathCounter,
                DefaultCommandName = "death",
                DefaultCommandEventType = DefaultCommandEventTypes.DeathIncremented
            },
            new()
            {
                Id = "death-decremented",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "counters",
                CategoryName = "Counters & Utilities",
                DisplayName = "Death Counter (!death) - Removed (-)",
                Description = "Triggers when the death counter is decremented for the current game",
                Icon = "RemoveCircle",
                Color = "Default",
                FeatureKey = FeatureKeys.DeathCounter,
                DefaultCommandName = "death",
                DefaultCommandEventType = DefaultCommandEventTypes.DeathDecremented
            },
            new()
            {
                Id = "death-reset",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "counters",
                CategoryName = "Counters & Utilities",
                DisplayName = "Death Counter (!death) - Reset",
                Description = "Triggers when the death counter is reset to 0 for the current game",
                Icon = "RestartAlt",
                Color = "Default",
                FeatureKey = FeatureKeys.DeathCounter,
                DefaultCommandName = "death",
                DefaultCommandEventType = DefaultCommandEventTypes.DeathReset
            },
            new()
            {
                Id = "death-set",
                Type = TriggerTypes.DefaultCommand,
                CategoryId = "counters",
                CategoryName = "Counters & Utilities",
                DisplayName = "Death Counter (!death) - Set",
                Description = "Triggers when the death counter is set to an exact number for the current game",
                Icon = "Edit",
                Color = "Default",
                FeatureKey = FeatureKeys.DeathCounter,
                DefaultCommandName = "death",
                DefaultCommandEventType = DefaultCommandEventTypes.DeathSet
            },

            // === Timers & Schedules ===
            new()
            {
                Id = "timer-group",
                Type = TriggerTypes.Timer,
                CategoryId = "timers",
                CategoryName = "Timers & Schedules",
                DisplayName = "Timer Group",
                Description = "Triggers actions on a recurring schedule or interval",
                Icon = "Timer",
                Color = "Info",
                FeatureKey = FeatureKeys.AutoTimer
            },
            new()
            {
                Id = "timer-streamtimerzero",
                Type = TriggerTypes.StreamTimerZero,
                CategoryId = "timers",
                CategoryName = "Timers & Schedules",
                DisplayName = "Stream Timer Reached Zero",
                Description = "Triggers when a counting-down stream timer reaches zero",
                Icon = "TimerOff",
                Color = "Info"
            },
            new()
            {
                Id = "credits-completed",
                Type = TriggerTypes.CreditsCompleted,
                CategoryId = "general",
                CategoryName = "General & Manual",
                DisplayName = "Stream Credits Completed",
                Description = "Triggers when the Stream Credits overlay finishes rolling",
                Icon = "MovieFilter",
                Color = "Warning"
            },

            // === Media & Audio ===
            new()
            {
                Id = "media-bannedsongrequest",
                Type = TriggerTypes.BannedSongRequest,
                CategoryId = "media",
                CategoryName = "Media & Audio",
                DisplayName = "Banned Song Request",
                Description = "Triggers when someone requests a song that has been banned",
                Icon = "MusicOff",
                Color = "Error",
                FeatureKey = FeatureKeys.MusicPlayer
            },

            // === General & Manual ===
            new()
            {
                Id = "general-manual",
                Type = TriggerTypes.Manual,
                CategoryId = "general",
                CategoryName = "General & Manual",
                DisplayName = "Manual",
                Description = "Triggers manually from the dashboard, hotkey, or API",
                Icon = "TouchApp",
                Color = "Default"
            }
        };

        public static bool IsTriggerAvailable(TriggerItemInfo item, IFeatureRuntimeCoordinator? coordinator)
        {
            if (coordinator == null) return true;
            if (!string.IsNullOrEmpty(item.FeatureKey))
            {
                return coordinator.IsEnabled(item.FeatureKey);
            }
            return true;
        }

        public static List<TriggerCategoryInfo> GetAvailableCategories(IFeatureRuntimeCoordinator? coordinator)
        {
            return Categories
                .Where(cat => AllTriggers.Any(t => t.CategoryId == cat.Id && IsTriggerAvailable(t, coordinator)))
                .OrderBy(cat => cat.Order)
                .ToList();
        }

        public static List<TriggerItemInfo> GetTriggersForCategory(string categoryId, IFeatureRuntimeCoordinator? coordinator)
        {
            return AllTriggers
                .Where(t => t.CategoryId.Equals(categoryId, StringComparison.OrdinalIgnoreCase) && IsTriggerAvailable(t, coordinator))
                .OrderBy(t => t.DisplayName)
                .ToList();
        }

        public static List<TriggerItemInfo> SearchTriggers(string searchText, IFeatureRuntimeCoordinator? coordinator)
        {
            if (string.IsNullOrWhiteSpace(searchText))
                return new List<TriggerItemInfo>();

            var query = searchText.Trim();

            return AllTriggers
                .Where(t => IsTriggerAvailable(t, coordinator))
                .Where(t =>
                    t.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    t.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    t.CategoryName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (t.DefaultCommandName != null && t.DefaultCommandName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                    (t.TwitchEventName != null && t.TwitchEventName.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(t => t.DisplayName)
                .ToList();
        }

        public static string GetDefaultCommandTriggerName(string commandName, string eventType) =>
            FindItem(TriggerTypes.DefaultCommand, commandName, eventType)?.DisplayName
            ?? $"{commandName} - {eventType.Split('.').Last()}";

        public static string GetDefaultCommandTriggerDisplayName(TriggerType trigger)
        {
            if (trigger.Type != TriggerTypes.DefaultCommand || string.IsNullOrWhiteSpace(trigger.Configuration))
                return trigger.Name;
            try
            {
                var configuration = JsonSerializer.Deserialize<DefaultCommandTriggerConfiguration>(trigger.Configuration);
                if (string.IsNullOrEmpty(configuration?.DefaultCommandName) || string.IsNullOrEmpty(configuration.EventType))
                    return trigger.Name;
                var legacyName = $"{configuration.DefaultCommandName}_{configuration.EventType.Split('.').Last()}";
                return string.Equals(trigger.Name, legacyName, StringComparison.OrdinalIgnoreCase)
                    ? FindItem(trigger.Type, configuration.DefaultCommandName, configuration.EventType)?.DisplayName ?? trigger.Name
                    : trigger.Name;
            }
            catch (JsonException)
            {
                return trigger.Name;
            }
        }

        public static TriggerItemInfo? FindItem(TriggerTypes type, string? defaultCommandName = null, string? eventType = null, string? twitchEventName = null)
        {
            if (type == TriggerTypes.DefaultCommand && !string.IsNullOrEmpty(defaultCommandName) && !string.IsNullOrEmpty(eventType))
            {
                return AllTriggers.FirstOrDefault(t =>
                    t.Type == TriggerTypes.DefaultCommand &&
                    string.Equals(t.DefaultCommandName, defaultCommandName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(t.DefaultCommandEventType, eventType, StringComparison.OrdinalIgnoreCase));
            }

            if (type == TriggerTypes.TwitchEvent && !string.IsNullOrEmpty(twitchEventName))
            {
                return AllTriggers.FirstOrDefault(t =>
                    t.Type == TriggerTypes.TwitchEvent &&
                    string.Equals(t.TwitchEventName, twitchEventName, StringComparison.OrdinalIgnoreCase));
            }

            return AllTriggers.FirstOrDefault(t => t.Type == type);
        }
    }
}

