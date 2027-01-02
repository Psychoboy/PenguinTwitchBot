using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.Overlay.TwitchVotes;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.TwitchServices
{
    /// <summary>
    /// Service for handling Twitch events and triggering corresponding actions
    /// </summary>
    public class TwitchEventActionHandler(
        IServiceScopeFactory serviceScopeFactory,
        ILogger<TwitchEventActionHandler> logger) : ITwitchEventActionHandler
    {
        private readonly SemaphoreSlim _eventLock = new(1, 1);

        public async Task HandleFollowAsync(FollowEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelFollow", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleCheerAsync(CheerEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelCheer", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleSubscribeAsync(SubscriptionEventArgs eventArgs)
        {
            var triggerName = eventArgs.IsRenewal ? "ChannelSubscriptionMessage" : "ChannelSubscribe";
            await ExecuteActionsForEventAsync(triggerName, TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleSubscriptionGiftAsync(SubscriptionGiftEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelSubscriptionGift", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleSubscriptionEndAsync(SubscriptionEndEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelSubscriptionEnd", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleChannelPointRedemptionAsync(ChannelPointRedeemEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelPointsCustomRewardRedemptionAdd", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleRaidAsync(RaidEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelRaid", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleStreamOnlineAsync()
        {
            await ExecuteActionsForEventAsync("StreamOnline", TwitchEventArgsConverter.StreamOnlineVariables());
        }

        public async Task HandleStreamOfflineAsync()
        {
            await ExecuteActionsForEventAsync("StreamOffline", TwitchEventArgsConverter.StreamOfflineVariables());
        }

        public async Task HandleChannelBanAsync(BanEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelBan", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleChannelUnbanAsync(BanEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelUnban", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleAdBreakBeginAsync(AdBreakStartEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelAdBreakBegin", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleBitsUseAsync(BitsUseEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelBitsUse", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleCustomPowerUpRedemptionAsync(CustomPowerUpRedemptionEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelCustomPowerUpRedemptionAdd", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public async Task HandleChatNotificationAsync(ChatNotificationEventArgs eventArgs)
        {
            await ExecuteActionsForEventAsync("ChannelChatNotification", TwitchEventArgsConverter.ToDictionary(eventArgs));
        }

        public Task HandleVoteEventAsync(string eventName, ConcurrentDictionary<string, string> variables) =>
            ExecuteActionsForEventAsync(eventName, variables);

        public async Task<IReadOnlyCollection<int>> GetEndingSoonSecondsAsync(string eventName)
        {
            try
            {
                await using var scope = serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.TwitchEvent, eventName);
                return actions
                    .SelectMany(a => a.Triggers)
                    .Where(t => t.Type == TriggerTypes.TwitchEvent && t.Enabled && t.Name == eventName)
                    .Select(t => TwitchEventTriggerConfig.FromJson(t.Configuration).SecondsRemaining ?? TwitchVoteEvents.DefaultSecondsRemaining)
                    .Distinct()
                    .ToList();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error reading the triggers for {EventName}", eventName);
                return [];
            }
        }

        private async Task ExecuteActionsForEventAsync(string triggerName, ConcurrentDictionary<string, string> variables)
        {
            try
            {
                await _eventLock.WaitAsync();

                await using var scope = serviceScopeFactory.CreateAsyncScope();
                var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

                var actions = await actionManagement.GetActionsByTriggerTypeAndNameEnabledAsync(
                    TriggerTypes.TwitchEvent,
                    triggerName);

                if (actions.Count == 0)
                {
                    logger.LogDebug("No actions configured for Twitch event: {TriggerName}", triggerName);
                    return;
                }

                // Filter actions based on trigger configuration
                var matchingActions = new List<ActionType>();
                foreach (var action in actions)
                {
                    // Get all enabled triggers of this type and name on the action
                    var triggers = action.Triggers.Where(t => 
                        t.Type == TriggerTypes.TwitchEvent && 
                        t.Enabled &&
                        t.Name == triggerName).ToList();

                    if (triggers.Count == 0) continue;

                    // Check if ANY of the triggers match the event variables
                    bool matchesAnyTrigger = false;
                    foreach (var trigger in triggers)
                    {
                        var config = TwitchEventTriggerConfig.FromJson(trigger.Configuration);

                        // An empty configuration has no filters, so it matches all events of this type
                        if (config.Matches(variables))
                        {
                            matchesAnyTrigger = true;
                            break;
                        }
                    }

                    if (matchesAnyTrigger)
                    {
                        matchingActions.Add(action);
                    }
                }

                if (matchingActions.Count == 0)
                {
                    logger.LogDebug("No actions matched configuration filters for Twitch event: {TriggerName}", triggerName);
                    return;
                }

                logger.LogInformation("Executing {Count} action(s) for Twitch event: {TriggerName}", matchingActions.Count, triggerName);

                foreach (var action in matchingActions)
                {
                    await actionService.EnqueueAction(variables, action);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error executing actions for Twitch event: {TriggerName}", triggerName);
            }
            finally
            {
                _eventLock.Release();
            }
        }
    }

    public interface ITwitchEventActionHandler
    {
        Task HandleFollowAsync(FollowEventArgs eventArgs);
        Task HandleCheerAsync(CheerEventArgs eventArgs);
        Task HandleSubscribeAsync(SubscriptionEventArgs eventArgs);
        Task HandleSubscriptionGiftAsync(SubscriptionGiftEventArgs eventArgs);
        Task HandleSubscriptionEndAsync(SubscriptionEndEventArgs eventArgs);
        Task HandleChannelPointRedemptionAsync(ChannelPointRedeemEventArgs eventArgs);
        Task HandleRaidAsync(RaidEventArgs eventArgs);
        Task HandleStreamOnlineAsync();
        Task HandleStreamOfflineAsync();
        Task HandleChannelBanAsync(BanEventArgs eventArgs);
        Task HandleChannelUnbanAsync(BanEventArgs eventArgs);
        Task HandleAdBreakBeginAsync(AdBreakStartEventArgs eventArgs);
        Task HandleBitsUseAsync(BitsUseEventArgs eventArgs);
        Task HandleCustomPowerUpRedemptionAsync(CustomPowerUpRedemptionEventArgs eventArgs);
        Task HandleChatNotificationAsync(ChatNotificationEventArgs eventArgs);
        Task HandleVoteEventAsync(string eventName, ConcurrentDictionary<string, string> variables);

        /// <summary>The distinct "seconds left" values of the enabled ending-soon triggers.</summary>
        Task<IReadOnlyCollection<int>> GetEndingSoonSecondsAsync(string eventName);
    }
}