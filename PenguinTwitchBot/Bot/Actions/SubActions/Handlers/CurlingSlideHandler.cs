using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Commands.Games.Curling;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class CurlingSlideHandler(ICurlingGameService curlingGameService, IViewerFeature? viewerFeature = null) : SubActionHandlerBase<CurlingSlideType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.CurlingSlide;

        protected override async Task<SubActionResult> ExecuteTypedAsync(CurlingSlideType curlingSubAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var resolvedUser = VariableReplacer.ReplaceVariables(curlingSubAction.Username ?? "%User%", variables).Trim();
            if (string.IsNullOrWhiteSpace(resolvedUser) || resolvedUser.Equals("%User%", StringComparison.OrdinalIgnoreCase))
            {
                resolvedUser = variables.TryGetValue("User", out var u) && !string.IsNullOrWhiteSpace(u) ? u : "Viewer";
            }

            var resolvedPowerStr = VariableReplacer.ReplaceVariables(curlingSubAction.Power ?? "", variables).Trim();
            double? parsedPower = null;
            if (double.TryParse(resolvedPowerStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) && double.IsFinite(p))
            {
                parsedPower = p;
            }

            var resolvedEmote = VariableReplacer.ReplaceVariables(curlingSubAction.EmoteOrImage ?? "", variables).Trim();
            if (resolvedEmote.Equals("%Args%", StringComparison.OrdinalIgnoreCase))
            {
                resolvedEmote = "";
            }

            var resolvedTheme = VariableReplacer.ReplaceVariables(curlingSubAction.ThemeOverrideId ?? "", variables).Trim();

            var eventArgs = CommandEventArgsConverter.FromDictionaryOrNull(variables) ?? new CommandEventArgs
            {
                Name = resolvedUser.ToLowerInvariant(),
                DisplayName = resolvedUser,
                Arg = resolvedEmote,
                FromOwnChannel = true
            };

            var userChanged = !string.Equals(eventArgs.DisplayName, resolvedUser, StringComparison.OrdinalIgnoreCase) &&
                              !string.Equals(eventArgs.Name, resolvedUser, StringComparison.OrdinalIgnoreCase);

            eventArgs.DisplayName = resolvedUser;
            eventArgs.Name = resolvedUser.ToLowerInvariant();
            if (userChanged)
            {
                eventArgs.UserId = string.Empty;
            }
            await DropGameUserKey.ResolveViewerIdentityAsync(viewerFeature, eventArgs);

            context?.LogMessage(subActionIndex, $"Triggering Curling Slide for {eventArgs.DisplayName}");
            await curlingGameService.TriggerCurlingSlideAsync(
                eventArgs,
                power: parsedPower,
                emoteOrImage: resolvedEmote,
                themeOverrideId: resolvedTheme,
                allowDirectUrlOrPath: true);
            return SubActionResult.Completed();
        }
    }
}

