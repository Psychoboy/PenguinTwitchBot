using System.Text.Json;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;

namespace PenguinTwitchBot.Bot.Actions.Recipes;

public enum StarterPackFieldType
{
    Text,
    Multiline,
    Number,
    Command,
    PointType
}

/// <summary>
/// Something the streamer can change before creating the item. A key that isn't one of the recipe's parameters is an
/// extra input, which the other values use as {Key}.
/// </summary>
public sealed record StarterPackField(
    string Key,
    string Label,
    string Value = "",
    StarterPackFieldType Type = StarterPackFieldType.Text,
    string Placeholder = "",
    string HelperText = "");

public sealed record StarterPackItem(
    string Id,
    string Title,
    string Description,
    string RecipeId,
    string ActionName,
    IReadOnlyList<StarterPackField> Fields)
{
    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<string> TwitchEvents { get; init; } = [];
    public int CommandGlobalCooldown { get; init; }

    public List<TriggerType> BuildTriggers() => TwitchEvents.Select(name => new TriggerType
    {
        Name = name,
        Type = TriggerTypes.TwitchEvent,
        Configuration = JsonSerializer.Serialize(new TwitchEventTriggerConfig { EventName = name }),
        Enabled = true
    }).ToList();
}

public sealed record StarterPack(string Id, string Title, string Description, IReadOnlyList<StarterPackItem> Items);

public static class StarterPacks
{
    public const string ActionNameKey = "ActionName";
    public const string CommandNameKey = "CommandName";

    public static IReadOnlyList<StarterPack> All { get; } =
    [
        new("chat-basics", "Chat basics", "Commands for your socials, Discord and hugs, plus a repeating reminder.",
        [
            new("socials", "Socials command", "Replies with the places viewers can find you.", "chat-command-reply", "Socials",
            [
                Command("socials"),
                new("Links", "Your links", Placeholder: "youtube.com/@you, instagram.com/you"),
                Message("ReplyText", "Reply", "Find me here: {Links}", "{Links} becomes the links you enter above.")
            ]),
            new("discord", "Discord command", "Replies with your Discord invite.", "chat-command-reply", "Discord",
            [
                Command("discord"),
                new("Invite", "Discord invite link", Placeholder: "https://discord.gg/your-invite"),
                Message("ReplyText", "Reply", "Join the Discord: {Invite}", "{Invite} becomes the link you enter above.")
            ]),
            new("hug", "Hug command", "Lets viewers hug each other.", "chat-command-reply", "Hug",
            [
                Command("hug"),
                Message("ReplyText", "Reply", "%user% gives %targetorself% a big hug!", "%targetorself% is the person they name, or themselves.")
            ]),
            new("reminder", "Repeating reminder", "Posts a message now and then while you're live and chat is active.", "timed-announcements", "Follow reminder",
            [
                Message("Message1", "Message", "Enjoying the stream? Hit follow so you don't miss the next one!"),
                new("IntervalSeconds", "Seconds between reminders", "1200", StarterPackFieldType.Number)
            ])
            {
                Parameters = new Dictionary<string, string> { ["TimerName"] = "{ActionName}", ["MinimumMessages"] = "15" }
            }
        ]),
        new("stream-alerts", "Stream alerts", "A chat message and an on-screen alert for follows, subs, raids and cheers.",
        [
            Alert("follow", "Follow alert", "When someone follows.", "New follower", "Thanks for the follow, %user%!", "%user% just followed!", "ChannelFollow"),
            Alert("sub", "Subscription alert", "When someone subscribes or resubscribes.", "New subscriber", "Thank you for subscribing, %user%!", "%user% just subscribed!", "ChannelSubscribe", "ChannelSubscriptionMessage"),
            Alert("raid", "Raid alert", "When another streamer raids you.", "Raid", "%user% is raiding with %numberofviewers% viewers. Welcome, raiders!", "%user% raided with %numberofviewers% viewers!", "ChannelRaid"),
            Alert("cheer", "Cheer alert", "When someone cheers with bits.", "Cheer", "Thanks for the %amount% bits, %user%!", "%user% cheered %amount% bits!", "ChannelCheer")
        ]),
        new("community-fun", "Community fun", "A raffle, a points reward for raids, and a fireworks command.",
        [
            new("raffle", "Timed raffle", "You or a moderator start it, viewers join, and the winner gets points. It runs for 10 minutes.", "timed-raffle", "Community raffle",
            [
                Command("startraffle", "StartCommandName", "Command to start it"),
                Command("joinraffle", "JoinCommandName", "Command to join"),
                Command("endraffle", "EndCommandName", "Command to end it early"),
                new("TotalAward", "Points for the winner", "1000", StarterPackFieldType.Number)
            ])
            {
                Parameters = new Dictionary<string, string> { ["RaffleName"] = "{ActionName}", ["RaffleKey"] = "{JoinCommandName}" }
            },
            new("raid-points", "Points for raids", "When you're raided, everyone in chat gets points.", "points-reward-command", "Raid points",
            [
                new("Amount", "Points for each person", "100", StarterPackFieldType.Number),
                new("PointTypeName", "Point type", Type: StarterPackFieldType.PointType),
                Message("MessageText", "Chat message", "%user% raided us, so everyone in chat gets {Amount} points!", "{Amount} becomes the points you enter above.")
            ])
            {
                Parameters = new Dictionary<string, string> { ["Operation"] = nameof(ManagePointsOperation.AddActive) },
                TwitchEvents = ["ChannelRaid"]
            },
            new("fireworks", "Fireworks command", "Sets off fireworks on your overlay, at most once a minute.", "fireworks-show", "Fireworks command",
            [
                Command("fireworks"),
                new("BurstCount", "Number of fireworks", "10", StarterPackFieldType.Number)
            ])
            {
                CommandGlobalCooldown = 60
            }
        ])
    ];

    private static StarterPackField Command(string value, string key = CommandNameKey, string label = "Command") =>
        new(key, label, value, StarterPackFieldType.Command);

    private static StarterPackField Message(string key, string label, string value, string helperText = "") =>
        new(key, label, value, StarterPackFieldType.Multiline, HelperText: helperText);

    private static StarterPackItem Alert(string id, string title, string description, string actionName, string message, string alertText, params string[] events) =>
        new(id, title, description, "twitch-event-reaction", actionName,
        [
            Message("MessageText", "Chat message", message),
            Message("AlertText", "On-screen text", alertText)
        ])
        {
            Parameters = new Dictionary<string, string> { ["AlertEnabled"] = "true" },
            TwitchEvents = events
        };
}
