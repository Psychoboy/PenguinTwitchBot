using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Moderation
{
    public class ChatPacingCommands(
        ILogger<ChatPacingCommands> logger,
        IServiceBackbone serviceBackbone,
        ICommandHandler commandHandler,
        Application.Notifications.IPenguinDispatcher dispatcher,
        IChatNoiseSettingsService chatNoiseSettings,
        IGamePacingService gamePacingService)
        : BaseCommandService(serviceBackbone, commandHandler, "ChatPacingCommands", dispatcher), IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await Register();
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override async Task Register()
        {
            const string moduleName = "Moderation";
            await RegisterDefaultCommand("chatmode", this, moduleName, Rank.Moderator);
            await RegisterDefaultCommand("quietmode", this, moduleName, Rank.Moderator);
            await RegisterDefaultCommand("blitzmode", this, moduleName, Rank.Moderator);
            logger.LogInformation("Registered chat pacing commands (!chatmode, !quietmode, !blitzmode)");
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();

            switch (command.CommandProperties.CommandName)
            {
                case "quietmode":
                    await SetModeAndReplyAsync(e, StreamChatPacingMode.Quiet);
                    break;
                case "blitzmode":
                    await SetModeAndReplyAsync(e, StreamChatPacingMode.Blitz);
                    break;
                case "chatmode":
                    await HandleChatModeAsync(e);
                    break;
            }

            return CommandResult.Ok();
        }

        private async Task HandleChatModeAsync(CommandEventArgs e)
        {
            var invoked = string.IsNullOrWhiteSpace(e.Command) ? "chatmode" : e.Command.TrimStart('!');
            var arg = e.Args.FirstOrDefault()?.Trim();
            if (string.IsNullOrWhiteSpace(arg))
            {
                var status = await gamePacingService.GetStatusAsync();
                var gapInfo = status.Mode == StreamChatPacingMode.Normal
                    ? $" (global gap: {status.GlobalGapSeconds}s, next allowed in {status.RemainingGapSeconds}s)"
                    : string.Empty;
                await ServiceBackbone.ResponseWithMessage(e, $"Stream Chat Mode is currently {status.Mode}{gapInfo}. Usage: !{invoked} quiet | normal | blitz");
                return;
            }

            if (Enum.TryParse<StreamChatPacingMode>(arg, ignoreCase: true, out var parsed) &&
                Enum.IsDefined(typeof(StreamChatPacingMode), parsed))
            {
                await SetModeAndReplyAsync(e, parsed);
                return;
            }

            await ServiceBackbone.ResponseWithMessage(e, $"Unknown mode. Use: !{invoked} quiet | normal | blitz");
        }

        private async Task SetModeAndReplyAsync(CommandEventArgs e, StreamChatPacingMode mode)
        {
            await chatNoiseSettings.SetPacingModeAsync(mode);
            if (mode == StreamChatPacingMode.Blitz)
            {
                gamePacingService.ResetCooldown();
            }

            var detail = mode switch
            {
                StreamChatPacingMode.Quiet => "Automated timed games/raffles paused so chat stays calm.",
                StreamChatPacingMode.Blitz => "Global game pacing gap lifted. Blitz Mode active!",
                _ => $"Normal pacing active ({await chatNoiseSettings.GetGlobalMinigameGapSecondsAsync()}s gap between timed games)."
            };

            await ServiceBackbone.ResponseWithMessage(e, $"Stream Chat Mode set to {mode}. {detail}");
        }
    }
}
