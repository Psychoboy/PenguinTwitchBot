using PenguinTwitchBot.Bot.Commands;

namespace PenguinTwitchBot.Bot.Core.Points
{
    public class PointsCommandHandler(
        IPointsSystem pointsSystem,
        ICommandHandler commandHandler,
        ICommandCostService commandCostService,
        ILogger<PointsCommandHandler> logger,
        Analytics.IUsageTracker? usageTracker = null) : Application.Notifications.INotificationHandler<RunCommandNotification>
    {
        public async Task Handle(RunCommandNotification notification, CancellationToken cancellationToken)
        {
            try
            {
                var eventArgs = notification.EventArgs;
                if (eventArgs == null) throw new ArgumentNullException(nameof(eventArgs));
                var pointCommand = await pointsSystem.GetPointCommand(eventArgs.Command);
                if (pointCommand == null) return;
                if(pointCommand.Disabled) return;
                if(CommandHandler.CheckIfAllowedInSharedChat(eventArgs, pointCommand) == false) return;
                if(await commandHandler.CheckPermission(pointCommand, eventArgs) == false) return;

                bool isCoolDownExpired = false;
                if (pointCommand.SayCooldown)
                {
                    isCoolDownExpired = await commandHandler.IsCoolDownExpiredWithMessage(eventArgs.Name, eventArgs.DisplayName, pointCommand);
                    if (!isCoolDownExpired) usageTracker?.Record(Analytics.UsageCategories.CommandCooldown, pointCommand.CommandName.ToLowerInvariant(), eventArgs.UserId);
                }
                else
                {
                    isCoolDownExpired = await commandHandler.IsCoolDownExpired(eventArgs.Name, pointCommand.CommandName);
                }
                if(isCoolDownExpired == false) return;
                if (!await commandCostService.TryChargeAsync(pointCommand, eventArgs)) return;

                await pointsSystem.RunCommand(eventArgs, pointCommand);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error running command: {command}", notification.EventArgs?.Command);
            }
        }
    }
}
