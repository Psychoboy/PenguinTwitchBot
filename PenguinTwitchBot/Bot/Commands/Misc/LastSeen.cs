using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;

namespace PenguinTwitchBot.Bot.Commands.Misc
{
    public class LastSeen : BaseCommandService, IHostedService
    {
        private readonly IViewerFeature _viewerFeature;
        private readonly ILogger<LastSeen> _logger;

        public LastSeen(
            ILogger<LastSeen> logger,
            IViewerFeature viewerFeature,
            IServiceBackbone serviceBackbone,
            Application.Notifications.IPenguinDispatcher dispatcher,
            ICommandHandler commandHandler
            ) : base(serviceBackbone, commandHandler, "LastSeen", dispatcher)
        {
            _viewerFeature = viewerFeature;
            _logger = logger;
        }

        public override async Task Register()
        {
            var moduleName = "LastSeen";
            await RegisterDefaultCommand("lastseen", this, moduleName);
            _logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            if (!command.CommandProperties.CommandName.Equals("lastseen")) return CommandResult.NoOp();

            if (string.IsNullOrWhiteSpace(e.TargetUser)) return CommandResult.SkipCooldown("Missing target user");

            var viewer = await _viewerFeature.GetViewerByUserName(e.TargetUser);
            if (viewer != null && viewer.LastSeen != DateTime.MinValue)
            {
                var seconds = Convert.ToInt32((DateTime.UtcNow - viewer.LastSeen).TotalSeconds);
                await RespondWithMessage(e, $"{viewer.NameWithTitle()} was last seen {StaticTools.ConvertToCompoundDuration(seconds)} ago");
            }
            else
            {
                await RespondWithMessage(e, string.Format("Have never seen {0}", e.Arg));
            }
            return CommandResult.Ok();
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Started {moduledname}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
