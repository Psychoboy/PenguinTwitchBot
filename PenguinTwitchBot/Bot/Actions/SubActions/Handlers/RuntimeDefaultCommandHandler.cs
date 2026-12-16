using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Models.Commands;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RuntimeDefaultCommandHandler(
        ICommandHandler commandHandler,
        ICommandCostService commandCostService,
        ILogger<RuntimeDefaultCommandHandler> logger,
        IFishingCooldownService? fishingCooldownService = null,
        Analytics.IUsageTracker? usageTracker = null) : SubActionHandlerBase<RuntimeDefaultCommandType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RuntimeDefaultCommand;
        static readonly ConcurrentDictionary<string, SemaphoreSlim> CommandLock = new();
        private string lastCommand = string.Empty;
        internal TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(10);

        protected override async Task<SubActionResult> ExecuteTypedAsync(RuntimeDefaultCommandType subAction, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {
            var eventArgs = Utilities.CommandEventArgsConverter.FromDictionaryOrNull(variables);
            if (eventArgs == null)
            {
                return SubActionResult.Failure(subAction, "Failed to convert variables to CommandEventArgs for RuntimeDefaultCommandHandler.");
            }
            SemaphoreSlim? lockInstance = null;
            try
            {
                lockInstance = await AcquireCommandLockAsync(eventArgs);
                var commandService = commandHandler.GetCommand(eventArgs.Command);
                if (commandService == null) return SubActionResult.Completed();

                var deferToDirectFishingCooldown = await IsDirectFishingCooldownActiveAsync(commandService.CommandProperties.CommandName);
                using var _ = ActionExecutionContext.PushCurrent(context);
                var result = await TryRunCommandAsync(eventArgs, commandService, deferToDirectFishingCooldown);
                if (result.ShouldApplyCooldown && !deferToDirectFishingCooldown)
                {
                    await ApplyCooldownsAsync(eventArgs, commandService);
                }
            }
            finally
            {
                if (eventArgs?.SkipLock == false)
                    lockInstance?.Release();
            }
            return SubActionResult.Completed();
        }

        private async Task<bool> IsDirectFishingCooldownActiveAsync(string? commandName)
        {
            if (fishingCooldownService == null || !string.Equals(commandName, "fish", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var status = await fishingCooldownService.GetStatusAsync(string.Empty);
            return status.ActiveCooldownSeconds > 0;
        }

        private async Task<SemaphoreSlim?> AcquireCommandLockAsync(CommandEventArgs eventArgs)
        {
            if (eventArgs.SkipLock) return null;

            var lockInstance = CommandLock.GetOrAdd(eventArgs.Command, _ => new SemaphoreSlim(1, 1));
            if (await lockInstance.WaitAsync(LockTimeout) == false)
            {
                logger.LogWarning("BaseCommand Lock expired while waiting... Last Locked Command: {lastCommand}", lastCommand);
                return null;
            }
            lastCommand = eventArgs.Command;
            return lockInstance;
        }

        private async Task<CommandResult> TryRunCommandAsync(CommandEventArgs eventArgs, Command commandService, bool skipCommandCooldownCheck)
        {
            if (commandService.CommandProperties.Disabled == false && CommandHandler.CheckIfAllowedInSharedChat(eventArgs, commandService.CommandProperties))
            {
                if (await commandHandler.CheckPermission(commandService.CommandProperties, eventArgs))
                {
                    if (!skipCommandCooldownCheck)
                    {
                        if (commandService.CommandProperties.SayCooldown)
                        {
                            if (await commandHandler.IsCoolDownExpiredWithMessage(eventArgs.Name, eventArgs.DisplayName, commandService.CommandProperties) == false)
                            {
                                usageTracker?.Record(Analytics.UsageCategories.CommandCooldown, commandService.CommandProperties.CommandName.ToLowerInvariant(), eventArgs.UserId);
                                return CommandResult.NoOp();
                            }
                        }
                        else
                        {
                            if (await commandHandler.IsCoolDownExpired(eventArgs.Name, commandService.CommandProperties.CommandName) == false) return CommandResult.NoOp();
                        }
                    }
                    return await ChargeAndRunAsync(eventArgs, commandService);
                }
            }
            return CommandResult.NoOp();
        }

        private async Task<CommandResult> ChargeAndRunAsync(CommandEventArgs eventArgs, Command commandService)
        {
            var properties = commandService.CommandProperties;
            if (!await commandCostService.TryChargeAsync(properties, eventArgs)) return CommandResult.NoOp();

            var used = false;
            try
            {
                var result = await commandService.CommandService.OnCommand(this, eventArgs);
                used = result.ShouldApplyCooldown;
                return result;
            }
            finally
            {
                if (!used) await commandCostService.RefundAsync(properties, eventArgs);
            }
        }

        private async Task ApplyCooldownsAsync(CommandEventArgs eventArgs, Command commandService)
        {
            if (commandService.CommandProperties.GlobalCooldown > 0)
            {
                var globalCooldown = CooldownHelper.CalculateCooldown(commandService.CommandProperties.GlobalCooldown, commandService.CommandProperties.GlobalCooldownMax);
                await commandHandler.AddGlobalCooldown(commandService.CommandProperties.CommandName, globalCooldown);
            }

            if (commandService.CommandProperties.UserCooldown > 0)
            {
                var userCooldown = CooldownHelper.CalculateCooldown(commandService.CommandProperties.UserCooldown, commandService.CommandProperties.UserCooldownMax);
                await commandHandler.AddCoolDown(eventArgs.Name, commandService.CommandProperties.CommandName, userCooldown);
            }
        }
    }
}

