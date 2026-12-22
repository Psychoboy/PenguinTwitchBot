using System.Collections.Concurrent;
using System.Globalization;
using PenguinTwitchBot.Bot.Overlay.EmoteEffects;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class EmoteEffectHandler(IEmoteEffectsService emoteEffects) : SubActionHandlerBase<EmoteEffectType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.EmoteEffect;

        protected override async Task<SubActionResult> ExecuteTypedAsync(EmoteEffectType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            var requested = EmoteEffectsService.SplitList(VariableReplacer.ReplaceVariables(subAction.Emotes, variables));
            var emotes = await emoteEffects.ResolveEmotesAsync(requested);
            if (requested.Count > emotes.Count)
                context?.LogMessage(subActionIndex, $"Skipped {requested.Count - emotes.Count} emote(s) that could not be found.");

            var spin = VariableReplacer.ReplaceVariables(subAction.Spin, variables).Trim();
            var spawned = await emoteEffects.SpawnAsync(new EmoteSpawnRequest(
                subAction.Effect,
                emotes,
                EmoteEffectSources.SubAction,
                Count: Optional(subAction.Count, variables, 1, 500, "Count"),
                DurationMs: Optional(subAction.DurationMs, variables, 500, 60000, "Duration"),
                Size: Optional(subAction.Size, variables, 8, 1080, "Size"),
                Spin: spin.Length > 0 ? spin : null,
                Text: VariableReplacer.ReplaceVariables(subAction.SpellText, variables),
                IgnoreLimits: subAction.IgnoreLimits));

            context?.LogMessage(subActionIndex, spawned > 0
                ? $"Showed {subAction.Effect} with {spawned} emote(s)."
                : "Nothing shown: no emotes, no text, Emote Effects is off, or the limit was reached.");
            return SubActionResult.Completed();
        }

        private static int? Optional(string template, ConcurrentDictionary<string, string> variables, int min, int max, string label)
        {
            if (string.IsNullOrWhiteSpace(template)) return null;
            var resolved = VariableReplacer.ReplaceVariables(template, variables).Trim();
            if (!int.TryParse(resolved, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                throw new ArgumentException($"{label} must resolve to a whole number.");
            return Math.Clamp(value, min, max);
        }
    }
}
