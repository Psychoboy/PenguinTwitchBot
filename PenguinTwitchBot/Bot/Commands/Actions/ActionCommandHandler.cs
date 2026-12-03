using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Actions
{
    public class ActionCommandHandler(
        IServiceScopeFactory serviceScopeFactory,
        ICommandHandler commandHandler,
        ILogger<ActionCommandHandler> logger,
        IFishingCooldownService? fishingCooldownService = null,
        IChatNoiseSettingsService? chatNoiseSettingsService = null) : Application.Notifications.INotificationHandler<RunCommandNotification>
    {
        static readonly KeyedSemaphore commandLocks = new(StringComparer.OrdinalIgnoreCase);

        public async Task Handle(RunCommandNotification notification, CancellationToken cancellationToken)
        {
            if (notification.EventArgs == null || string.IsNullOrWhiteSpace(notification.EventArgs.Command))
                return;

            using var cmdLock = await commandLocks.AcquireAsync(notification.EventArgs.Command, cancellationToken);
            try
            {
                await using var scope = serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();
                var actionCommandService = scope.ServiceProvider.GetRequiredService<IActionCommandService>();

                // Get the action command to check its properties
                var actionCommand = await actionCommandService.GetByCommandNameAsync(notification.EventArgs.Command); 

                if (actionCommand == null) return;

                // Check if command is disabled
                if (actionCommand.Disabled) return;

                // Check broadcaster-only restriction
                if (!CommandHandler.CheckIfAllowedInSharedChat(notification.EventArgs, actionCommand))
                {
                    logger.LogWarning("User {User} attempted to run broadcaster-only command {Command}", notification.EventArgs.DisplayName, actionCommand.CommandName);
                    return;
                }

                // Check permissions
                if (!await commandHandler.CheckPermission(actionCommand, notification.EventArgs))
                {
                    logger.LogWarning("User {User} does not have permission to run command {Command}", notification.EventArgs.DisplayName, actionCommand.CommandName);
                    return;
                }

                // If Fishing's direct normal/tournament cooldown is configured (> 0) for the linked fishing command,
                // it overrides this Action Command's own cooldowns so tournament cooldowns are never blocked by UserCooldown.
                var directFishingCooldown = await TryGetDirectFishingCooldownAsync(actionCommand.CommandName, notification.EventArgs.UserId);
                var deferToDirectFishingCooldown = directFishingCooldown is { ActiveCooldownSeconds: > 0 };

                if (deferToDirectFishingCooldown)
                {
                    if (directFishingCooldown!.IsOnCooldown)
                    {
                        await TrySendFishingCooldownMessageAsync(scope.ServiceProvider, actionCommand.CommandName, notification.EventArgs, directFishingCooldown.RemainingSeconds);
                        return;
                    }
                }
                else
                {
                    // Check cooldowns
                    if (actionCommand.SayCooldown)
                    {
                        if (!await commandHandler.IsGlobalCoolDownExpiredWithMessageForAction(
                            notification.EventArgs.Name,
                            notification.EventArgs.DisplayName,
                            actionCommand.CommandName))
                            return;
                    }
                    else
                    {
                        if (!await commandHandler.IsCoolDownExpired(
                            notification.EventArgs.Name,
                            actionCommand.CommandName))
                            return;
                    }
                }

                // Get and execute actions
                var actions = await actionManagement.GetActionsByCommandIdEnabledAsync(actionCommand.Id);

                if(actions.Count == 0)
                {
                    logger.LogDebug("No actions found or all disabled for command {Command}", notification.EventArgs.Command);
                    return;
                }

                var dictionary = CommandEventArgsConverter.ToDictionary(notification.EventArgs);
                dictionary[ActionExecutionVariableKeys.CooldownCommandName] = actionCommand.CommandName;
                dictionary[ActionExecutionVariableKeys.CooldownUserName] = notification.EventArgs.Name;
                dictionary[ActionExecutionVariableKeys.TriggerDisplayName] = notification.EventArgs.DisplayName;

                // Set cooldowns before enqueue to close race windows between rapid invocations.
                if (!deferToDirectFishingCooldown)
                {
                    if (actionCommand.GlobalCooldown > 0)
                    {
                        var globalCooldown = CooldownHelper.CalculateCooldown(actionCommand.GlobalCooldown, actionCommand.GlobalCooldownMax);
                        await commandHandler.AddGlobalCooldown(actionCommand.CommandName, globalCooldown);
                    }

                    if (actionCommand.UserCooldown > 0)
                    {
                        var userCooldown = CooldownHelper.CalculateCooldown(actionCommand.UserCooldown, actionCommand.UserCooldownMax);
                        await commandHandler.AddCoolDown(
                            notification.EventArgs.Name,
                            actionCommand.CommandName,
                            userCooldown);
                    }
                }

                foreach (var action in actions)
                {
                    await actionService.EnqueueAction(dictionary, action);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error handling action command {Command}", notification.EventArgs?.Command);
            }
        }

        private async Task<FishingCooldownStatus?> TryGetDirectFishingCooldownAsync(string? commandName, string? userId)
        {
            if (fishingCooldownService == null || chatNoiseSettingsService == null || string.IsNullOrWhiteSpace(commandName))
            {
                return null;
            }

            var configuredFishingCommand = (await chatNoiseSettingsService.GetFishingChatCommandNameAsync()).TrimStart('!').Trim();
            if (string.IsNullOrWhiteSpace(configuredFishingCommand))
            {
                return null;
            }

            if (!string.Equals(commandName.TrimStart('!').Trim(), configuredFishingCommand, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return await fishingCooldownService.GetStatusAsync(userId ?? string.Empty);
        }

        private async Task TrySendFishingCooldownMessageAsync(
            IServiceProvider serviceProvider,
            string commandName,
            Events.Chat.CommandEventArgs eventArgs,
            int remainingSeconds)
        {
            if (chatNoiseSettingsService != null && await chatNoiseSettingsService.GetSuppressCooldownChatMessagesAsync())
            {
                return;
            }

            var fishingService = serviceProvider.GetService<IFishingService>();
            var serviceBackbone = serviceProvider.GetService<IServiceBackbone>();
            if (fishingService == null || serviceBackbone == null)
            {
                return;
            }

            var settings = await fishingService.GetSettings();
            if (settings?.AnnounceCooldownInChat != true)
            {
                return;
            }

            var displayName = !string.IsNullOrWhiteSpace(eventArgs.DisplayName) ? eventArgs.DisplayName : eventArgs.Name;
            await serviceBackbone.SendChatMessage(displayName, $"!{commandName.TrimStart('!')} is still on cooldown ({remainingSeconds}s remaining).");
        }
    }
}
