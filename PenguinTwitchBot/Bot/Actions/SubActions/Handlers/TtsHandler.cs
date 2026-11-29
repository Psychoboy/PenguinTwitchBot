using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands.TTS;
using PenguinTwitchBot.Bot.Commands.Moderation;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class TtsHandler(
        ITTSService ttsService,
        IModeratorFilterService? moderatorFilterService = null,
        ILogger<TtsHandler>? logger = null) : SubActionHandlerBase<TtsType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.Tts;

        protected override async Task<SubActionResult> ExecuteTypedAsync(TtsType ttsType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.IsNullOrEmpty(ttsType.Text))
            {
                return SubActionResult.Failure(ttsType, "TTS message is null or empty");
            }

            var message = VariableReplacer.ReplaceVariables(ttsType.Text, variables);

            if (moderatorFilterService != null && !await moderatorFilterService.IsPermittedAsync(message))
            {
                context?.LogMessage(subActionIndex, "TTS message rejected by moderator filter.");
                logger?.LogWarning("TTS message rejected by moderator filter: {Message}", message);
                return SubActionResult.UserFacingFailure(ttsType, "TTS message was rejected by the moderator filter.");
            }

            BaseVoice? voice;
            if (string.IsNullOrEmpty(ttsType.Name))
            {
                voice = await ttsService.GetRandomVoice();
            }
            else
            {
                var name = VariableReplacer.ReplaceVariables(ttsType.Name, variables);
                voice = await ttsService.GetRandomVoice(name);
            }

            await ttsService.SayMessage(voice, message);
            return SubActionResult.Completed();
        }
    }
}

