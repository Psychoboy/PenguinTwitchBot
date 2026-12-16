using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Application.ChatMessage.Notifications;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Helpers;
using System.Text.RegularExpressions;

namespace PenguinTwitchBot.Bot.Commands.Actions
{
    public class ActionKeywordHandler(
        IServiceScopeFactory serviceScopeFactory,
        ICommandHandler commandHandler,
        ICommandCostService commandCostService,
        IServiceBackbone serviceBackbone,
        IActionKeywordCache keywordCache,
        ILogger<ActionKeywordHandler> logger) : Application.Notifications.INotificationHandler<ReceivedChatMessage>
    {
        static readonly KeyedSemaphore keywordLocks = new(StringComparer.OrdinalIgnoreCase);

        public async Task Handle(ReceivedChatMessage notification, CancellationToken cancellationToken)
        {
            try
            {
                if (notification.EventArgs == null || string.IsNullOrWhiteSpace(notification.EventArgs.Message))
                    return;

                // Ignore commands (messages starting with !)
                if (notification.EventArgs.Message.StartsWith("!"))
                    return;

                // Get cached keywords
                var keywordsWithRegex = await keywordCache.GetKeywordsAsync();

                foreach (var keywordEntry in keywordsWithRegex)
                {
                    var keyword = keywordEntry.Keyword;
                    bool isMatch = false;

                    // Check if the message matches the keyword
                    if (keyword.IsRegex)
                    {
                        if (keywordEntry.CompiledRegex != null)
                        {
                            try
                            {
                                isMatch = keywordEntry.CompiledRegex.IsMatch(notification.EventArgs.Message);
                            }
                            catch (RegexMatchTimeoutException)
                            {
                                logger.LogWarning("Regex timeout for keyword {KeywordName}", keyword.CommandName);
                                continue;
                            }
                        }
                        else
                        {
                            logger.LogWarning("Invalid regex for keyword {KeywordName}, skipping", keyword.CommandName);
                            continue;
                        }
                    }
                    else
                    {
                        isMatch = notification.EventArgs.Message.Contains(keyword.CommandName, 
                            keyword.IsCaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
                    }

                    if (!isMatch) continue;

                    // Convert chat message to command event args for permission checks
                    string? firstEmoteUrl = null;
                    if (notification.EventArgs.Fragments != null)
                    {
                        foreach (var f in notification.EventArgs.Fragments)
                        {
                            if (string.Equals(f.Type, "emote", StringComparison.OrdinalIgnoreCase) &&
                                !string.IsNullOrWhiteSpace(f.EmoteUrl))
                            {
                                firstEmoteUrl = f.EmoteUrl.EndsWith("/1.0", StringComparison.OrdinalIgnoreCase)
                                    ? string.Concat(f.EmoteUrl.AsSpan(0, f.EmoteUrl.Length - 4), "/3.0")
                                    : f.EmoteUrl;
                                break;
                            }
                        }
                    }

                    var commandEventArgs = new CommandEventArgs
                    {
                        Arg = notification.EventArgs.Message,
                        Args = notification.EventArgs.Message.Split(" ").ToList(),
                        IsWhisper = false,
                        Name = notification.EventArgs.Name,
                        DisplayName = notification.EventArgs.DisplayName,
                        IsBroadcaster = notification.EventArgs.IsBroadcaster,
                        IsMod = notification.EventArgs.IsMod,
                        IsSub = notification.EventArgs.IsSub,
                        IsVip = notification.EventArgs.IsVip,
                        UserId = notification.EventArgs.UserId,
                        MessageId = notification.EventArgs.MessageId,
                        Color = !string.IsNullOrWhiteSpace(notification.EventArgs.Color) ? notification.EventArgs.Color : notification.EventArgs.ResolvedColor,
                        ResolvedColor = notification.EventArgs.ResolvedColor,
                        FromOwnChannel = notification.EventArgs.FromOwnChannel,
                        Fragments = notification.EventArgs.Fragments ?? [],
                        Badges = notification.EventArgs.Badges ?? [],
                        EmoteUrl = firstEmoteUrl
                    };

                    if (!CommandHandler.CheckIfAllowedInSharedChat(commandEventArgs, keyword))
                    {
                        logger.LogWarning("User {User} attempted to trigger broadcaster-only keyword {Keyword}", 
                            notification.EventArgs.DisplayName, keyword.CommandName);
                        continue;
                    }

                    // Check permissions
                    if (!await commandHandler.CheckPermission(keyword, commandEventArgs))
                    {
                        logger.LogWarning("User {User} does not have permission to trigger keyword {Keyword}", 
                            notification.EventArgs.DisplayName, keyword.CommandName);
                        continue;
                    }

                    using var keywordLock = await keywordLocks.AcquireAsync($"keyword {keyword.CommandName}", cancellationToken);
                    // Check cooldowns
                    if (keyword.SayCooldown)
                    {
                        if (!await commandHandler.IsGlobalCoolDownExpiredWithMessageForAction(
                            notification.EventArgs.Name,
                            notification.EventArgs.DisplayName,
                            $"keyword {keyword.CommandName}"))
                            continue;
                    }
                    else
                    {
                        if (!await commandHandler.IsCoolDownExpired(
                            notification.EventArgs.Name,
                            $"keyword {keyword.CommandName}"))
                            continue;
                    }

                    // Get and execute actions triggered by this keyword
                    await using var scope = serviceScopeFactory.CreateAsyncScope();
                    var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
                    var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

                    var actions = await actionManagement.GetActionsByKeywordIdEnabledAsync(keyword.Id);

                    if (actions.Count == 0)
                    {
                        continue;
                    }

                    // Stays quiet when they can't pay, because they may not have meant to trigger anything.
                    var canRun = actions.Any(action => !action.OnlineOnly || serviceBackbone.IsOnline);
                    if (canRun && !await commandCostService.TryChargeAsync(keyword, commandEventArgs, announce: false))
                    {
                        continue;
                    }

                    var dictionary = CommandEventArgsConverter.ToDictionary(commandEventArgs);
                    dictionary[ActionExecutionVariableKeys.CooldownCommandName] = $"keyword {keyword.CommandName}";
                    dictionary[ActionExecutionVariableKeys.CooldownUserName] = notification.EventArgs.Name;
                    dictionary[ActionExecutionVariableKeys.TriggerDisplayName] = notification.EventArgs.DisplayName;

                    // Set cooldowns before enqueue to close race windows between rapid invocations.
                    if (keyword.GlobalCooldown > 0)
                    {
                        var globalCooldown = CooldownHelper.CalculateCooldown(keyword.GlobalCooldown, keyword.GlobalCooldownMax);
                        await commandHandler.AddGlobalCooldown($"keyword {keyword.CommandName}", globalCooldown);
                    }

                    if (keyword.UserCooldown > 0)
                    {
                        var userCooldown = CooldownHelper.CalculateCooldown(keyword.UserCooldown, keyword.UserCooldownMax);
                        await commandHandler.AddCoolDown(
                            notification.EventArgs.Name,
                            $"keyword {keyword.CommandName}",
                            userCooldown);
                    }

                    foreach (var action in actions)
                    {
                        await actionService.EnqueueAction(dictionary, action);
                    }

                    // Only trigger the first matching keyword
                    break;
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error handling keyword triggers");
            }
        }
    }
}
