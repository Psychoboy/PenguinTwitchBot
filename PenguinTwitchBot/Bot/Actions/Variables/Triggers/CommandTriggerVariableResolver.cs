using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;

namespace PenguinTwitchBot.Bot.Actions.Variables.Triggers;

/// <summary>
/// Resolves variables for Command and Keyword triggers.
/// </summary>
public class CommandTriggerVariableResolver : ITriggerVariableResolver
{
    public bool CanHandle(TriggerTypes triggerType) =>
        triggerType is TriggerTypes.Command or TriggerTypes.Keyword;

    public void ResolveVariables(
        TriggerType trigger,
        Dictionary<string, ActionVariableInfo> variables,
        string? sourcePrefix = null)
    {
        const string category = "Triggers";
        var triggerName = !string.IsNullOrWhiteSpace(trigger.Name) ? trigger.Name : trigger.Type.ToString();

        var label = trigger.Type switch
        {
            TriggerTypes.Command => "Command",
            TriggerTypes.Keyword => "Keyword",
            _ => "Command"
        };
        var source = sourcePrefix != null ? $"{sourcePrefix} ({label}: {triggerName})" : $"Trigger: {label} ({triggerName})";

        AddCommandVariables(variables, source, category);
    }

    internal static void AddCommandVariables(Dictionary<string, ActionVariableInfo> variables, string source, string category)
    {
        variables.SetVariable("User", "The username of the chatter executing the command", source, category, "penguin_fan");
        variables.SetVariable("Name", "The username of the chatter", source, category, "penguin_fan");
        variables.SetVariable("DisplayName", "The display name of the chatter", source, category, "Penguin_Fan");
        variables.SetVariable("Args", "The arguments passed after the command", source, category, "arg1 arg2");
        variables.SetVariable("TargetUser", "The targeted user (either 1st argument or command invoker)", source, category, "target_viewer");
        variables.SetVariable("IsMod", "True if the chatter is a channel moderator", source, category, "true");
        variables.SetVariable("IsVip", "True if the chatter is a channel VIP", source, category, "false");
        variables.SetVariable("IsSub", "True if the chatter is a channel subscriber", source, category, "true");
        variables.SetVariable("IsBroadcaster", "True if the chatter is the broadcaster", source, category, "false");
        variables.SetVariable("UserId", "Twitch user ID of the chatter", source, category, "12345678");
        variables.SetVariable("Args_0", "The first word after the command. Also Args_1 and so on", source, category, "arg1");
        variables.SetVariable("target", "The first word after the command, without @", source, category, "target_viewer");
        variables.SetVariable("targetorself", "The first word after the command, or the chatter if there is none", source, category, "target_viewer");
        variables.SetVariable("Command", "The command that was used, without the prefix", source, category, "spinwheel");
        variables.SetVariable("Arg", "Same as Args", source, category, "arg1 arg2");
        variables.SetVariable("Message", "Same as Args", source, category, "arg1 arg2");
        variables.SetVariable("rawInput", "Same as Args", source, category, "arg1 arg2");
        variables.SetVariable("IsSubOrHigher", "True if the chatter is a subscriber, VIP, moderator or the broadcaster", source, category, "true");
        variables.SetVariable("IsVipOrHigher", "True if the chatter is a VIP, moderator or the broadcaster", source, category, "true");
        variables.SetVariable("IsModOrHigher", "True if the chatter is a moderator or the broadcaster", source, category, "true");
        variables.SetVariable("EmoteUrl", "Image URL of the first emote in the message; empty if there is none", source, category, "https://static-cdn.jtvnw.net/emoticons/v2/305954156/default/dark/1.0");
    }
}

