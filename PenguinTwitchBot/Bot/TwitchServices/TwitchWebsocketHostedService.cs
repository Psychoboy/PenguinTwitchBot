using PenguinTwitchBot.Application.ChatMessage.Notifications;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Models.Chat;
using PenguinTwitchBot.Bot.Overlay.TwitchVotes;
using PenguinTwitchBot.Bot.Services.Chat;
using Microsoft.Extensions.Caching.Memory;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.TwitchApi.EventSub.Websockets;
using PenguinTwitchBot.TwitchApi.EventSub.EventArgs;
using PenguinTwitchBot.TwitchApi.EventSub.EventArgs.Channel;
using PenguinTwitchBot.TwitchApi.EventSub.SubscriptionTypes.Channel;
using PenguinTwitchBot.TwitchApi.EventSub.Websockets.Models;

namespace PenguinTwitchBot.Bot.TwitchServices
{
    public partial class TwitchWebsocketHostedService(
        ILogger<TwitchWebsocketHostedService> logger,
        IServiceBackbone eventService,
        IEventSubWebsocketClient eventSubWebsocketClient,
        ISubscriptionTracker subscriptionHistory,
        IChatMessageIdTracker messageIdTracker,
        IMemoryCache memoryCache,
        ITwitchService twitchService,
        TimeProvider timeProvider,
        Application.Notifications.IPenguinDispatcher dispatcher,
        ITwitchEventActionHandler twitchEventActionHandler,
        IChatColorService chatColorService,
        IFollowTracker followTracker,
        ITwitchVoteService twitchVoteService,
        PenguinTwitchBot.Services.IEmoteService? emoteService = null) : ITwitchWebsocketHostedService
    {
        internal readonly ConcurrentDictionary<string, DateTime> SubCache = new();
        static readonly SemaphoreSlim _subscriptionLock = new(1);
        internal volatile bool Reconnecting;
        internal TimeSpan KeepAliveTimer = TimeSpan.MinValue;
        internal ITimer? JoinTimer;
        internal DateTimeOffset LastMessageReceived = DateTimeOffset.MinValue;
        internal CancellationTokenSource? _lifetimeCts;

        internal async Task ChannelChatMessage(object? _, ChannelChatMessageEventArgs payload)
        {
            if (messageIdTracker.IsSelfMessage(payload.Event.MessageId)) return;
            if (DidProcessMessage(payload.Metadata)) return;

            // Ignore chat messages that are not for OUR channel. The shared websocket can
            // temporarily carry a channel.chat.message subscription for a raided channel
            // (Raid Reward feature); those must not be processed as our own chat.
            var broadcasterId = await twitchService.GetBroadcasterUserId();
            if (!string.IsNullOrEmpty(broadcasterId) &&
                !string.Equals(payload.Event.BroadcasterUserId, broadcasterId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var message = payload.Event.Message;
            var messageText = ViewerInputSanitizer.Sanitize(MessageRegex().Replace(message.Text, string.Empty).Trim());

            if (string.IsNullOrEmpty(payload.Event.ChannelPointsCustomRewardId) == false)
            {
                var channelPoint = await twitchService.GetCustomReward(payload.Event.ChannelPointsCustomRewardId);
                if (channelPoint == null)
                {
                    logger.LogError("Failed to get channel point");
                    return;
                }

                var fragments = (message.Fragments ?? []).Select(f => MapFragment(f, emoteService)).ToList();
                var firstEmote = fragments.FirstOrDefault(f => f.Type == "emote" && !string.IsNullOrWhiteSpace(f.EmoteUrl));
                string? firstEmoteUrl = firstEmote?.EmoteUrl;

                var channelPointRedeemEventArgs = new ChannelPointRedeemEventArgs
                {
                    UserId = payload.Event.ChatterUserId,
                    Sender = payload.Event.ChatterUserName,
                    Username = payload.Event.ChatterUserLogin,
                    Title = channelPoint.Title,
                    UserInput = messageText,
                    EmoteUrl = firstEmoteUrl,
                    Fragments = fragments
                };


                await eventService.OnChannelPointRedeem(
                    payload.Event.ChatterUserId,
                   payload.Event.ChatterUserName.ToLower(),
                   channelPoint.Title,
                   messageText);
                await twitchEventActionHandler.HandleChannelPointRedemptionAsync(channelPointRedeemEventArgs);
                logger.LogInformation("Channel pointed redeemed: {Title} by {user} userInput: {userInput}", channelPoint.Title, payload.Event.ChatterUserName, messageText);
            }
            else
            {
                logger.LogInformation("CHATMSG: {name}: {message}", payload.Event.ChatterUserName, messageText);
                await Task.WhenAll([ProcessCommandMessage(payload.Event), ProcessChatMessage(payload.Event)]);
            }
        }

        internal async Task OnChannelChatNotification(object? _, ChannelChatNotificationEventArgs payload)
        {
            if (messageIdTracker.IsSelfMessage(payload.Event.MessageId)) return;
            if (DidProcessMessage(payload.Metadata)) return;

            try
            {
                if (string.IsNullOrWhiteSpace(payload.Event.SourceBroadcasterUserId) &&
                    string.Equals(payload.Event.NoticeType, "resub", StringComparison.OrdinalIgnoreCase) &&
                    payload.Event.Resub != null &&
                    !payload.Event.ChatterIsAnonymous)
                {
                    await subscriptionHistory.RecordSubscriptionAsync(
                        userId: payload.Event.ChatterUserId,
                        username: payload.Event.ChatterUserLogin,
                        displayName: payload.Event.ChatterUserName,
                        tier: payload.Event.Resub.SubTier,
                        isGift: payload.Event.Resub.IsGift,
                        gifterName: payload.Event.Resub.GifterIsAnonymous == true ? null : (payload.Event.Resub.GifterUserName ?? payload.Event.Resub.GifterUserLogin),
                        isAnonymousGift: payload.Event.Resub.GifterIsAnonymous == true,
                        totalMonths: payload.Event.Resub.CumulativeMonths,
                        consecutiveMonths: payload.Event.Resub.StreakMonths,
                        isRenewal: true);
                }

                var eventArgs = CreateChatNotificationEventArgs(payload.Event);
                logger.LogInformation("ChatNotification: {NoticeType} from {User}", eventArgs.NoticeType, eventArgs.DisplayName);
                await eventService.OnChatNotification(eventArgs);
                await twitchEventActionHandler.HandleChatNotificationAsync(eventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing chat notification");
            }
        }

        internal ChatNotificationEventArgs CreateChatNotificationEventArgs(ChannelChatNotification e)
        {
            var fragments = (e.Message?.Fragments ?? []).Select(f => MapFragment(f, emoteService)).ToList();
            var firstEmote = fragments.FirstOrDefault(f => f.Type == "emote" && !string.IsNullOrWhiteSpace(f.EmoteUrl));
            string? firstEmoteUrl = firstEmote?.EmoteUrl;

            return new ChatNotificationEventArgs
            {
                UserId = e.ChatterUserId,
                Name = e.ChatterUserLogin,
                DisplayName = e.ChatterUserName,
                IsAnonymous = e.ChatterIsAnonymous,
                NoticeType = e.NoticeType,
                SystemMessage = e.SystemMessage,
                Message = ViewerInputSanitizer.Sanitize(e.Message?.Text),
                EmoteUrl = firstEmoteUrl,
                Fragments = fragments,
                Sub = e.Sub == null ? null : new ChatNotificationSubInfo
                {
                    SubTier = e.Sub.SubTier,
                    DurationMonths = e.Sub.DurationMonths,
                    IsPrime = e.Sub.IsPrime,
                },
                Resub = e.Resub == null ? null : new ChatNotificationResubInfo
                {
                    CumulativeMonths = e.Resub.CumulativeMonths,
                    DurationMonths = e.Resub.DurationMonths,
                    StreakMonths = e.Resub.StreakMonths,
                    SubTier = e.Resub.SubTier,
                    IsPrime = e.Resub.IsPrime,
                    IsGift = e.Resub.IsGift,
                    GifterIsAnonymous = e.Resub.GifterIsAnonymous,
                    GifterUserId = e.Resub.GifterUserId,
                    GifterUserName = e.Resub.GifterUserName,
                    GifterUserLogin = e.Resub.GifterUserLogin,
                },
                SubGift = e.SubGift == null ? null : new ChatNotificationSubGiftInfo
                {
                    DurationMonths = e.SubGift.DurationMonths,
                    CumulativeTotal = e.SubGift.CumulativeTotal,
                    RecipientUserId = e.SubGift.RecipientUserId,
                    RecipientUserName = e.SubGift.RecipientUserName,
                    RecipientUserLogin = e.SubGift.RecipientUserLogin,
                    SubTier = e.SubGift.SubTier,
                    CommunityGiftId = e.SubGift.CommunityGiftId,
                },
                CommunitySubGift = e.CommunitySubGift == null ? null : new ChatNotificationCommunitySubGiftInfo
                {
                    Id = e.CommunitySubGift.Id,
                    Total = e.CommunitySubGift.Total,
                    SubTier = e.CommunitySubGift.SubTier,
                    CumulativeTotal = e.CommunitySubGift.CumulativeTotal,
                },
                GiftPaidUpgrade = e.GiftPaidUpgrade == null ? null : new ChatNotificationGiftPaidUpgradeInfo
                {
                    GifterIsAnonymous = e.GiftPaidUpgrade.GifterIsAnonymous,
                    GifterUserId = e.GiftPaidUpgrade.GifterUserId,
                    GifterUserName = e.GiftPaidUpgrade.GifterUserName,
                    GifterUserLogin = e.GiftPaidUpgrade.GifterUserLogin,
                },
                PrimePaidUpgrade = e.PrimePaidUpgrade == null ? null : new ChatNotificationPrimePaidUpgradeInfo
                {
                    SubTier = e.PrimePaidUpgrade.SubTier,
                },
                Raid = e.Raid == null ? null : new ChatNotificationRaidInfo
                {
                    UserId = e.Raid.UserId,
                    UserName = e.Raid.UserName,
                    UserLogin = e.Raid.UserLogin,
                    ViewerCount = e.Raid.ViewerCount,
                    ProfileImageUrl = e.Raid.ProfileImageUrl,
                },
                PayItForward = e.PayItForward == null ? null : new ChatNotificationPayItForwardInfo
                {
                    GifterIsAnonymous = e.PayItForward.GifterIsAnonymous,
                    GifterUserId = e.PayItForward.GifterUserId,
                    GifterUserName = e.PayItForward.GifterUserName,
                    GifterUserLogin = e.PayItForward.GifterUserLogin,
                    RecipientUserId = e.PayItForward.RecipientUserId,
                    RecipientUserName = e.PayItForward.RecipientUserName,
                    RecipientUserLogin = e.PayItForward.RecipientUserLogin,
                },
                Announcement = e.Announcement == null ? null : new ChatNotificationAnnouncementInfo
                {
                    Color = e.Announcement.Color,
                },
                CharityDonation = e.CharityDonation == null ? null : new ChatNotificationCharityDonationInfo
                {
                    CharityName = e.CharityDonation.Name,
                    AmountValue = e.CharityDonation.Amount.Value,
                    AmountDecimalPlaces = e.CharityDonation.Amount.DecimalPlaces,
                    AmountCurrency = e.CharityDonation.Amount.Currency,
                },
                BitsBadgeTier = e.BitsBadgeTier == null ? null : new ChatNotificationBitsBadgeTierInfo
                {
                    Tier = e.BitsBadgeTier.Tier,
                },
                WatchStreak = e.WatchStreak == null ? null : new ChatNotificationWatchStreakInfo
                {
                    StreakCount = e.WatchStreak.StreakCount,
                    ChannelPointsAwarded = e.WatchStreak.ChannelPointsAwarded,
                },
            };
        }

        internal Task ChannelChatMessageDelete(object? _, ChannelChatMessageDeleteEventArgs args)
        {
            logger.LogInformation("CHATMSG DELETE: MessageId: {messageId} User: {userName}", args.Event.MessageId, args.Event.TargetUserName);
            return dispatcher.Publish(new DeletedChatMessage { EventArgs = args });
        }

        internal Task ChannelSuspiciousUserMessage(object? _, ChannelSuspiciousUserMessageEventArgs args)
        {
            if (messageIdTracker.IsSelfMessage(args.Event.Message.MessageId)) return Task.CompletedTask;
            if (DidProcessMessage(args.Metadata)) return Task.CompletedTask;
            logger.LogInformation("SUSPICIOUS CHAT: {name}: {message}", args.Event.UserName, args.Event.Message.Text);
            var e = args.Event;
            var messageText = args.Event.Message.Text;
            messageText = ViewerInputSanitizer.Sanitize(MessageRegex().Replace(messageText, string.Empty).Trim());
            var chatMessage = new ChatMessageEventArgs
            {
                Message = messageText,
                UserId = e.UserId,
                Name = e.UserLogin,
                DisplayName = e.UserName,
                IsSub = false,
                IsMod = false,
                IsVip = false,
                IsBroadcaster = false,
            };
            return dispatcher.Publish(new ReceivedChatMessage { EventArgs = chatMessage });
        }

        internal async Task ProcessChatMessage(TwitchApi.EventSub.SubscriptionTypes.Channel.ChannelChatMessage e)
        {
            var fromOwnChannel = string.IsNullOrWhiteSpace(e.SourceBroadcasterUserId);
            if (fromOwnChannel && e.Badges != null)
            {
                var subBadge = e.Badges.FirstOrDefault(b =>
                    (string.Equals(b.SetId, "subscriber", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(b.SetId, "founder", StringComparison.OrdinalIgnoreCase)) &&
                    int.TryParse(b.Info, out var parsedMonths) &&
                    parsedMonths > 0);
                if (subBadge != null && int.TryParse(subBadge.Info, out var badgeMonths) && badgeMonths > 0)
                {
                    var isActiveSubscriber = e.IsSubscriber ||
                        string.Equals(subBadge.SetId, "subscriber", StringComparison.OrdinalIgnoreCase);
                    await subscriptionHistory.RecordChatSubscriberBadgeMonthsAsync(
                        e.ChatterUserId,
                        e.ChatterUserLogin,
                        e.ChatterUserName,
                        badgeMonths,
                        isActiveSubscriber: isActiveSubscriber);
                }
            }

            var messageText = e.Message.Text;
            messageText = ViewerInputSanitizer.Sanitize(MessageRegex().Replace(messageText, string.Empty).Trim());

            var fragments = (e.Message.Fragments ?? [])
                .Select(f => MapFragment(f, emoteService))
                .ToList();

            var badges = (e.Badges ?? [])
                .Select(b => new ChatOverlayBadge { SetId = b.SetId, Id = b.Id })
                .ToList();

            var chatMessage = new ChatMessageEventArgs
            {
                Message = messageText,
                UserId = e.ChatterUserId,
                Name = e.ChatterUserLogin.ToLower(),
                DisplayName = e.ChatterUserName,
                IsSub = e.IsSubscriber,
                IsMod = e.IsModerator,
                IsVip = e.IsVip,
                IsBroadcaster = e.IsBroadcaster,
                MessageId = e.MessageId,
                FromOwnChannel = fromOwnChannel,
                Fragments = fragments,
                Badges = badges,
                ResolvedColor = chatColorService.GetOrAssignColor(e.ChatterUserId, e.Color),
            };
            await dispatcher.Publish(new ReceivedChatMessage { EventArgs = chatMessage });
        }

        internal static ChatOverlayFragment MapFragment(TwitchApi.EventSub.Models.Chat.ChatMessageFragment f, PenguinTwitchBot.Services.IEmoteService? emoteService = null)
        {
            if (f.Type == "emote" && f.Emote != null)
            {
                var format = (f.Emote.Format?.Contains("animated") == true) ? "animated" : "static";
                var url = $"https://static-cdn.jtvnw.net/emoticons/v2/{f.Emote.Id}/{format}/dark/1.0";
                if (!string.IsNullOrWhiteSpace(f.Text))
                {
                    emoteService?.TrackEmote(f.Text, url);
                }
                return new ChatOverlayFragment
                {
                    Type = "emote",
                    Text = f.Text,
                    EmoteId = f.Emote.Id,
                    EmoteProvider = "twitch",
                    EmoteUrl = url,
                };
            }

            if (f.Type == "cheermote" && f.Cheermote != null)
            {
                return new ChatOverlayFragment
                {
                    Type = "cheermote",
                    Text = f.Text,
                    EmoteId = f.Cheermote.Prefix,
                    EmoteProvider = "twitch",
                    CheerAmount = f.Cheermote.Bits,
                };
            }

            return new ChatOverlayFragment
            {
                Type = f.Type ?? "text",
                Text = ViewerInputSanitizer.Sanitize(f.Text, trim: false),
            };
        }

        internal async Task ProcessCommandMessage(TwitchApi.EventSub.SubscriptionTypes.Channel.ChannelChatMessage e)
        {
            if (e.Message.Text.StartsWith('!') == false) return;
            var messageText = e.Message.Text;
            messageText = ViewerInputSanitizer.Sanitize(MessageRegex().Replace(messageText, string.Empty).Trim());
            var argsFull = messageText.Split(' ', 2);
            var command = argsFull[0];
            var ArgumentsAsString = argsFull.Length > 1 ? argsFull[1] : "";
            var ArgumentsAsList = string.IsNullOrWhiteSpace(ArgumentsAsString) ? [] : ArgumentsAsString.Split(" ").ToList();

            var fragments = (e.Message.Fragments ?? [])
                .Select(f => MapFragment(f, emoteService))
                .ToList();

            var badges = (e.Badges ?? [])
                .Select(b => new ChatOverlayBadge { SetId = b.SetId, Id = b.Id })
                .ToList();

            string? firstEmoteUrl = null;
            if (fragments.Count > 0)
            {
                var candidateEmoteText = ArgumentsAsList.Count > 0 ? ArgumentsAsList[0] : null;
                var isExplicitPath = !string.IsNullOrWhiteSpace(candidateEmoteText) &&
                    (candidateEmoteText.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                     candidateEmoteText.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                     candidateEmoteText.StartsWith('/'));

                if (!isExplicitPath)
                {
                    ChatOverlayFragment? emoteFragment = null;
                    if (ArgumentsAsList.Count > 0)
                    {
                        foreach (var argToken in ArgumentsAsList)
                        {
                            if (string.IsNullOrWhiteSpace(argToken)) continue;
                            emoteFragment = fragments.FirstOrDefault(f =>
                                f.Type == "emote" &&
                                !string.IsNullOrWhiteSpace(f.EmoteUrl) &&
                                string.Equals(f.Text?.Trim(), argToken.Trim(), StringComparison.OrdinalIgnoreCase));
                            if (emoteFragment != null)
                            {
                                break;
                            }
                        }
                    }
                    else
                    {
                        emoteFragment = fragments.FirstOrDefault(f => f.Type == "emote" && !string.IsNullOrWhiteSpace(f.EmoteUrl));
                    }

                    firstEmoteUrl = emoteFragment?.EmoteUrl;
                }
            }

            var resolvedColor = chatColorService.GetOrAssignColor(e.ChatterUserId, e.Color);
            var eventArgs = new CommandEventArgs
            {
                Command = command[1..].ToLower(),
                Arg = ArgumentsAsString,
                Args = ArgumentsAsList,
                IsWhisper = false,
                UserId = e.ChatterUserId,
                Name = e.ChatterUserLogin,
                DisplayName = e.ChatterUserName,
                Color = resolvedColor,
                ResolvedColor = resolvedColor,
                IsSub = e.IsSubscriber,
                IsMod = e.IsModerator,
                IsVip = e.IsVip,
                IsBroadcaster = e.IsBroadcaster,
                TargetUser = ArgumentsAsList.Count > 0 ? ArgumentsAsList[0].Replace("@", "").Trim() : "",
                FromOwnChannel = string.IsNullOrWhiteSpace(e.SourceBroadcasterUserId),
                MessageId = e.MessageId,
                EmoteUrl = firstEmoteUrl,
                Fragments = fragments,
                Badges = badges
            };
            await eventService.OnCommand(eventArgs);
        }

        public async Task AdBreak(AdBreakStartEventArgs e)
        {
            await eventService.OnAdBreakStartEvent(e);
        }

        internal async Task ChannelAdBreakBegin(object? _, TwitchApi.EventSub.EventArgs.Channel.ChannelAdBreakBeginEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("Ad Begin. Length: {length} Started At: {startedAt} Automatic: {automatic}", payload.Event.DurationSeconds, payload.Event.StartedAt, payload.Event.IsAutomatic);
                var ev = new AdBreakStartEventArgs
                {
                    Automatic = payload.Event.IsAutomatic,
                    Length = payload.Event.DurationSeconds,
                    StartedAt = payload.Event.StartedAt
                };
                await twitchEventActionHandler.HandleAdBreakBeginAsync(ev);
                await AdBreak(ev);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal Task OnChannelPollBegin(object? _, ChannelPollEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPollAsync(payload.Event, started: true));

        internal Task OnChannelPollProgress(object? _, ChannelPollEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPollAsync(payload.Event));

        internal Task OnChannelPollEnd(object? _, ChannelPollEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPollAsync(payload.Event));

        internal Task OnChannelPredictionBegin(object? _, ChannelPredictionEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPredictionAsync(payload.Event, started: true));

        internal Task OnChannelPredictionProgress(object? _, ChannelPredictionEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPredictionAsync(payload.Event));

        internal Task OnChannelPredictionLock(object? _, ChannelPredictionEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPredictionAsync(payload.Event, locked: true));

        internal Task OnChannelPredictionEnd(object? _, ChannelPredictionEventArgs payload) =>
            HandleVote(payload.Metadata, () => twitchVoteService.OnPredictionAsync(payload.Event));

        private async Task HandleVote(TwitchApi.EventSub.EventSubMetadata metadata, Func<Task> handle)
        {
            try
            {
                if (DidProcessMessage(metadata)) return;
                await handle();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing a poll or prediction event");
            }
        }

        internal async Task OnChannelUnBan(object? _, ChannelUnbanEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("OnChannelUnBan {UserLogin}", payload.Event.UserLogin);
                await eventService.OnViewerBan(payload.Event.UserId, payload.Event.UserLogin, true, null);
                var eventArgs = new BanEventArgs
                {
                    UserId = payload.Event.UserId,
                    Name = payload.Event.UserLogin,
                    DisplayName = payload.Event.UserName,
                    UserName = payload.Event.UserName,
                    UserLogin = payload.Event.UserLogin,
                    ModeratorUserId = payload.Event.ModeratorUserId,
                    ModeratorLogin = payload.Event.ModeratorUserLogin,
                    ModeratorUserName = payload.Event.ModeratorUserName,
                    IsPermanent = false,
                    IsUnBan = true
                };
                await twitchEventActionHandler.HandleChannelUnbanAsync(eventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelBan(object? _, ChannelBanEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                if (payload.Event.IsPermanent == false)
                {
                    logger.LogInformation("{UserLogin} timed out by {Moderator}.", payload.Event.UserLogin, payload.Event.ModeratorUserLogin);
                    await dispatcher.Publish(new BannedChatUser { UserId = payload.Event.UserId });
                    return;
                }
                logger.LogInformation("{UserLogin} banned by {Moderator}", payload.Event.UserLogin, payload.Event.ModeratorUserLogin);
                await dispatcher.Publish(new BannedChatUser { UserId = payload.Event.UserId });
                
                await eventService.OnViewerBan(payload.Event.UserId, payload.Event.UserLogin, false, payload.Event.EndsAt);
                var eventArgs = new BanEventArgs
                {
                    UserId = payload.Event.UserId,
                    Name = payload.Event.UserLogin,
                    DisplayName = payload.Event.UserName,
                    UserName = payload.Event.UserName,
                    UserLogin = payload.Event.UserLogin,
                    ModeratorUserId = payload.Event.ModeratorUserId,
                    ModeratorLogin = payload.Event.ModeratorUserLogin,
                    ModeratorUserName = payload.Event.ModeratorUserName,
                    Reason = payload.Event.Reason,
                    BannedAt = payload.Event.BannedAt,
                    IsPermanent = payload.Event.IsPermanent,
                    IsUnBan = false,
                    BanEndsAt = payload.Event.EndsAt
                };
                await twitchEventActionHandler.HandleChannelBanAsync(eventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelRaid(object? _, ChannelRaidEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;

                var broadcasterId = await twitchService.GetBroadcasterUserId();
                var isOutgoing = !string.IsNullOrEmpty(broadcasterId) &&
                    string.Equals(payload.Event.FromBroadcasterUserId, broadcasterId, StringComparison.OrdinalIgnoreCase);

                if (isOutgoing)
                {
                    logger.LogInformation("OnChannelRaid OUTGOING to {TargetName}", payload.Event.ToBroadcasterUserName);
                    await eventService.OnOutgoingRaid(new Events.OutgoingRaidEventArgs
                    {
                        TargetUserId = payload.Event.ToBroadcasterUserId,
                        TargetUserName = payload.Event.ToBroadcasterUserLogin,
                        TargetDisplayName = payload.Event.ToBroadcasterUserName,
                        NumberOfViewers = payload.Event.Viewers
                    });
                    return;
                }

                logger.LogInformation("OnChannelRaid from {BroadcasterName}", payload.Event.FromBroadcasterUserName);

                var raidEventArgs = new Events.RaidEventArgs
                {
                    Name = payload.Event.FromBroadcasterUserLogin,
                    UserId = payload.Event.FromBroadcasterUserId,
                    DisplayName = payload.Event.FromBroadcasterUserName,
                    NumberOfViewers = payload.Event.Viewers
                };

                await eventService.OnIncomingRaid(raidEventArgs);
                await twitchEventActionHandler.HandleRaidAsync(raidEventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal bool DidProcessMessage(TwitchApi.EventSub.EventSubMetadata eventSubMetadata)
        {
            if (memoryCache.TryGetValue(eventSubMetadata.MessageId, out var _))
            {
                logger.LogWarning("Already processed message: {MessageId} - {MessageType} - {MessageTimestamp}", eventSubMetadata.MessageId, eventSubMetadata.MessageType, eventSubMetadata.MessageTimestamp);
                return true;
            }

            memoryCache.Set(eventSubMetadata.MessageId, eventSubMetadata.MessageId, TimeSpan.FromMinutes(10));
            return false;
        }

        public async Task StreamOffline()
        {
            try
            {
                logger.LogInformation("Stream is offline");
                eventService.IsOnline = false;
                await eventService.OnStreamEnded();
                await twitchEventActionHandler.HandleStreamOfflineAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnStreamOffline(object? _, TwitchApi.EventSub.EventArgs.Stream.StreamOfflineEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                await StreamOffline();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }
        
        public async Task StreamOnline()
        {
            try
            {
                logger.LogInformation("Stream is online");
                eventService.IsOnline = true;
                await eventService.OnStreamStarted();
                await twitchEventActionHandler.HandleStreamOnlineAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnStreamOnline(object? _, TwitchApi.EventSub.EventArgs.Stream.StreamOnlineEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                await StreamOnline();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelSubscription(object? _, ChannelSubscribeEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("onChannelSubscription: {UserLogin} -- IsGift?: {IsGift} Tier- {Tier}"
                , payload.Event.UserLogin, payload.Event.IsGift, payload.Event.Tier);

                var hadPreviousSub = await CheckIfPreviousSub(payload.Event.UserLogin);
                await subscriptionHistory.RecordSubscriptionAsync(
                    userId: payload.Event.UserId,
                    username: payload.Event.UserLogin,
                    displayName: payload.Event.UserName,
                    tier: payload.Event.Tier,
                    isGift: payload.Event.IsGift,
                    isRenewal: false);

                var subscriptionEventArgs = new Events.SubscriptionEventArgs
                {
                    Name = payload.Event.UserLogin,
                    UserId = payload.Event.UserId,
                    DisplayName = payload.Event.UserName,
                    IsGift = payload.Event.IsGift,
                    Tier = payload.Event.Tier,
                    HadPreviousSub = hadPreviousSub
                };

                await eventService.OnSubscription(subscriptionEventArgs);
                await twitchEventActionHandler.HandleSubscribeAsync(subscriptionEventArgs);
                if (emoteService != null && !string.IsNullOrWhiteSpace(payload.Event.UserId))
                {
                    _ = Task.Run(() => emoteService.RefreshViewerEmotesFromStoredTokenAsync(payload.Event.UserId, bypassRateLimit: true));
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal Task<bool> CheckIfPreviousSub(string userLogin)
        {
            return subscriptionHistory.ExistingSub(userLogin);
        }

        internal async Task OnChannelSubscriptionRenewal(object? _, ChannelSubscriptionMessageEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("OnChannelSubscriptionRenewal: {UserLogin}", payload.Event.UserLogin);
                var hadPreviousSub = await CheckIfPreviousSub(payload.Event.UserLogin);
                await subscriptionHistory.RecordSubscriptionAsync(
                    userId: payload.Event.UserId,
                    username: payload.Event.UserLogin,
                    displayName: payload.Event.UserName,
                    tier: payload.Event.Tier,
                    isGift: null,
                    totalMonths: payload.Event.CumulativeMonths,
                    consecutiveMonths: payload.Event.StreakMonths,
                    isRenewal: true);

                var subscriptionEventArgs = new Events.SubscriptionEventArgs
                {
                    Name = payload.Event.UserLogin,
                    UserId = payload.Event.UserId,
                    DisplayName = payload.Event.UserName,
                    Count = payload.Event.CumulativeMonths,
                    Streak = payload.Event.StreakMonths,
                    Tier = payload.Event.Tier,
                    IsRenewal = true,
                    Message = ViewerInputSanitizer.Sanitize(payload.Event.Message?.Text),
                    HadPreviousSub = hadPreviousSub
                };

                await eventService.OnSubscription(subscriptionEventArgs);
                await twitchEventActionHandler.HandleSubscribeAsync(subscriptionEventArgs);
                if (emoteService != null && !string.IsNullOrWhiteSpace(payload.Event.UserId))
                {
                    _ = Task.Run(() => emoteService.RefreshViewerEmotesFromStoredTokenAsync(payload.Event.UserId, bypassRateLimit: true));
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }
        internal async Task OnChannelSubscriptionGift(object? _, ChannelSubscriptionGiftEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("OnChannelSubscriptionGift: {UserLogin}", payload.Event.UserLogin);

                var subscriptionGiftEventArgs = new Events.SubscriptionGiftEventArgs
                {
                    Name = payload.Event.UserLogin,
                    UserId = payload.Event.UserId,
                    DisplayName = payload.Event.UserName,
                    GiftAmount = payload.Event.Total,
                    TotalGifted = payload.Event.CumulativeTotal
                };

                await eventService.OnSubscriptionGift(subscriptionGiftEventArgs);
                await twitchEventActionHandler.HandleSubscriptionGiftAsync(subscriptionGiftEventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelSubscriptionEnd(object? _, ChannelSubscriptionEndEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;

                logger.LogInformation("OnChannelSubscriptionEnd: {UserLogin}", payload.Event.UserLogin);
                await subscriptionHistory.RecordSubscriptionEndAsync(payload.Event.UserId, payload.Event.UserLogin);

                var subscriptionEndEventArgs = new SubscriptionEndEventArgs
                {
                    Name = payload.Event.UserLogin,
                    UserId = payload.Event.UserId
                };

                await eventService.OnSubscriptionEnd(payload.Event.UserLogin, payload.Event.UserId);
                await twitchEventActionHandler.HandleSubscriptionEndAsync(subscriptionEndEventArgs);
                if (!string.IsNullOrWhiteSpace(payload.Event.UserId))
                {
                    _ = Task.Run(() => emoteService?.RefreshViewerEmotesFromStoredTokenAsync(payload.Event.UserId, bypassRateLimit: true) ?? Task.CompletedTask);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }


        internal async Task OnChannelCheer(object? _, ChannelCheerEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("OnChannelCheer: {UserLogin}", payload.Event.UserLogin ?? "Anonymous");

                var cheerEventArgs = new Events.CheerEventArgs
                {
                    UserId = payload.Event.UserId,
                    Name = payload.Event.UserLogin,
                    DisplayName = payload.Event.UserName,
                    Amount = payload.Event.Bits,
                    Message = ViewerInputSanitizer.Sanitize(payload.Event.Message),
                    IsAnonymous = payload.Event.IsAnonymous
                };

                await eventService.OnCheer(payload.Event);
                await twitchEventActionHandler.HandleCheerAsync(cheerEventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelBitsUse(object? _, ChannelBitsUseEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                logger.LogInformation("OnChannelBitsUse: {UserLogin}", payload.Event.UserLogin);

                var bitsFragments = new List<ChatOverlayFragment>();
                string? firstEmoteUrl = null;
                if (payload.Event.Message?.Fragments != null)
                {
                    foreach (var f in payload.Event.Message.Fragments)
                    {
                        if (string.Equals(f.Type, "emote", StringComparison.OrdinalIgnoreCase) &&
                            f.Emote != null &&
                            !string.IsNullOrWhiteSpace(f.Emote.Id))
                        {
                            var format = (f.Emote.Format?.Contains("animated") == true) ? "animated" : "static";
                            var url = $"https://static-cdn.jtvnw.net/emoticons/v2/{f.Emote.Id}/{format}/dark/1.0";
                            firstEmoteUrl ??= url;
                            bitsFragments.Add(new ChatOverlayFragment
                            {
                                Type = "emote",
                                Text = f.Text ?? string.Empty,
                                EmoteId = f.Emote.Id,
                                EmoteProvider = "twitch",
                                EmoteUrl = url
                            });
                        }
                        else
                        {
                            bitsFragments.Add(new ChatOverlayFragment
                            {
                                Type = f.Type ?? "text",
                                Text = ViewerInputSanitizer.Sanitize(f.Text, trim: false)
                            });
                        }
                    }
                }

                if (payload.Event.PowerUp?.Emote != null && !string.IsNullOrWhiteSpace(payload.Event.PowerUp.Emote.Id))
                {
                    var powerUpEmoteUrl = $"https://static-cdn.jtvnw.net/emoticons/v2/{payload.Event.PowerUp.Emote.Id}/default/dark/1.0";
                    firstEmoteUrl ??= powerUpEmoteUrl;
                    bitsFragments.Add(new ChatOverlayFragment
                    {
                        Type = "emote",
                        Text = payload.Event.PowerUp.Emote.Name ?? string.Empty,
                        EmoteId = payload.Event.PowerUp.Emote.Id,
                        EmoteProvider = "twitch",
                        EmoteUrl = powerUpEmoteUrl
                    });
                }

                var bitsUseEventArgs = new BitsUseEventArgs
                {
                    Name = payload.Event.UserLogin,
                    DisplayName = payload.Event.UserName,
                    Amount = payload.Event.Bits,
                    Message = ViewerInputSanitizer.Sanitize(payload.Event.Message?.Text),
                    UserId = payload.Event.UserId,
                    Type = payload.Event.Type,
                    BroadcasterUserId = payload.Event.BroadcasterUserId,
                    BroadcasterUserLogin = payload.Event.BroadcasterUserLogin,
                    BroadcasterUserName = payload.Event.BroadcasterUserName,
                    IsPowerUp = payload.Event.PowerUp != null,
                    PowerUp = payload.Event.PowerUp == null ? null : new PowerUp
                    {
                        Type = payload.Event.PowerUp.Type,
                        EmoteId = payload.Event.PowerUp.Emote?.Id,
                    },
                    IsCustomPowerUp = payload.Event.CustomPowerUp != null,
                    CustomPowerUp = payload.Event.CustomPowerUp == null ? null : new CustomPowerUp
                    {
                        Title = payload.Event.CustomPowerUp.Title,
                        RewardId = payload.Event.CustomPowerUp.RewardId,
                    },
                    HasBitsMessage = payload.Event.Message != null,
                    BitsMessage = payload.Event.Message == null ? null : new BitsMessage
                    {
                        Text = ViewerInputSanitizer.Sanitize(payload.Event.Message.Text),
                        Emotes = payload.Event.Message.Fragments?.Select(emote => new BitsEmote
                        {
                            Text = ViewerInputSanitizer.Sanitize(emote.Text, trim: false),
                            Type = emote.Type,
                            EmoteId = emote.Emote?.Id,
                            EmoteSetId = emote.Emote?.EmoteSetId,
                            EmoteOwnerId = emote.Emote?.OwnerId,
                            EmoteFormat = emote.Emote?.Format,
                        }).ToList() ?? []
                    },
                    EmoteUrl = firstEmoteUrl,
                    Fragments = bitsFragments
                };

                await eventService.OnBitsUse(bitsUseEventArgs);
                await twitchEventActionHandler.HandleBitsUseAsync(bitsUseEventArgs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnCustomPowerUpRedeemed(object? _, ChannelCustomPowerUpRedemptionEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                var powerUp = payload.Event.CustomPowerUp;
                logger.LogInformation("Custom Power-up redeemed: {Title} by {UserLogin}", powerUp.Title, payload.Event.UserLogin);

                await twitchEventActionHandler.HandleCustomPowerUpRedemptionAsync(new CustomPowerUpRedemptionEventArgs
                {
                    RedemptionId = payload.Event.Id,
                    UserId = payload.Event.UserId,
                    Username = payload.Event.UserLogin,
                    DisplayName = payload.Event.UserName,
                    RewardId = powerUp.Id,
                    Title = powerUp.Title,
                    Prompt = powerUp.Prompt ?? string.Empty,
                    Bits = powerUp.Bits,
                    UserInput = ViewerInputSanitizer.Sanitize(payload.Event.UserInput)
                });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelPointRedeemed(object? _, ChannelPointsCustomRewardRedemptionEventArgs payload)
        {
            try
            {
                if (DidProcessMessage(payload.Metadata)) return;
                if (string.IsNullOrWhiteSpace(payload.Event.UserInput) == false) return; //Ignore wait for chat message

                var channelPointRedeemEventArgs = new ChannelPointRedeemEventArgs
                {
                    UserId = payload.Event.UserId,
                    Sender = payload.Event.UserName,
                    Username = payload.Event.UserLogin,
                    Title = payload.Event.Reward.Title,
                    UserInput = ViewerInputSanitizer.Sanitize(payload.Event.UserInput ?? string.Empty)
                };

                await eventService.OnChannelPointRedeem(
                    payload.Event.UserId,
                    payload.Event.UserName,
                    payload.Event.Reward.Title);
                await twitchEventActionHandler.HandleChannelPointRedemptionAsync(channelPointRedeemEventArgs);
                logger.LogInformation("Channel pointed redeemed: {Title} by {user} status {status}", payload.Event.Reward.Title, payload.Event.UserName, payload.Event.Status);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in websocket message");
            }
        }

        internal async Task OnChannelFollow(object? _, ChannelFollowEventArgs e)
        {
            var beganDispatch = false;
            try
            {
                if (DidProcessMessage(e.Metadata)) return;
                logger.LogInformation("OnChannelFollow: {UserLogin}", e.Event.UserLogin);

                beganDispatch = await followTracker.TryBeginFollowDispatchAsync(
                    e.Event.UserId,
                    e.Event.UserLogin,
                    e.Event.UserName,
                    e.Event.FollowedAt.UtcDateTime);

                if (!beganDispatch)
                {
                    logger.LogInformation(
                        "Ignoring re-follow for {UserLogin} ({UserId}); viewer has previously followed.",
                        e.Event.UserLogin,
                        e.Event.UserId);
                    return;
                }

                var followEventArgs = new FollowEventArgs
                {
                    Username = e.Event.UserLogin,
                    UserId = e.Event.UserId,
                    DisplayName = e.Event.UserName,
                    FollowDate = e.Event.FollowedAt.UtcDateTime
                };

                await eventService.OnFollow(e.Event);
                await twitchEventActionHandler.HandleFollowAsync(followEventArgs);
                await followTracker.CompleteFollowDispatchAsync(e.Event.UserId);
                beganDispatch = false;
            }
            catch (Exception ex)
            {
                if (beganDispatch)
                {
                    followTracker.ReleaseFollowDispatch(e.Event.UserId);
                }
                logger.LogError(ex, "Error in websocket message");
            }
        }


        internal Task MessageReceived(object? _, TwitchApi.EventSub.EventArgs.MessageReceivedEventArgs args)
        {
            LastMessageReceived = timeProvider.GetLocalNow();
            return Task.CompletedTask;
        }

        internal async Task OnErrorOccurred(object? _, ErrorOccurredEventArgs e)
        {
            logger.LogInformation(e.Exception, "Websocket error occured: {message}", e.Message);

            await Reconnect(_lifetimeCts?.Token ?? CancellationToken.None);
        }

        internal Task OnWebsocketReconnected(object? _, EventArgs e)
        {
            logger.LogWarning("Twitch Websocket {SessionId} reconnected", eventSubWebsocketClient.SessionId);
            return Task.CompletedTask;
        }

        internal async Task OnWebsocketDisconnected(object? _, EventArgs e)
        {
            await Reconnect(_lifetimeCts?.Token ?? CancellationToken.None);
        }

        public Task Reconnect()
        {
            return Reconnect(_lifetimeCts?.Token ?? CancellationToken.None);
        }

        public async Task Reconnect(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            if (Reconnecting)
            {
                logger.LogWarning("Already reconnecting, ignoring");
                return;
            }
            
            Reconnecting = true;
            subscriptionHistory.RecordDisconnect(timeProvider.GetUtcNow().UtcDateTime);
            try
            {
                logger.LogWarning("Twitch Websocket Disconnected");
                var delayCounter = 1;
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        if(!await twitchService.ValidateAndRefreshToken()) throw new Exception("Failed to refresh token");

                        logger.LogWarning("Attempting to reconnect to Twitch Websocket");
                        if (await eventSubWebsocketClient.ReconnectAsync(cancellationToken))
                        {
                            subscriptionHistory.RecordDisconnect(timeProvider.GetUtcNow().UtcDateTime);
                            logger.LogInformation("Twitch Websocket Reconnected");
                            return;
                        }
                        logger.LogWarning("Twitch Websocket Reconnect failed");
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Error reconnecting to Twitch Websocket");
                    }
                    delayCounter *= 2;
                    if (delayCounter > 30) delayCounter = 30;
                    logger.LogError("Twitch Websocket reconnection failed! Attempting again in {delayCounter} seconds.", delayCounter);
                    await Task.Delay(delayCounter * 1000, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Expected during shutdown.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception when trying to reconnect after being disconnected");
            }
            finally
            {
                Reconnecting = false;
            }
        }

        internal Task Connect(CancellationToken cancellationToken = default) =>
            ConnectWithDelay(cancellationToken);

        internal TimeSpan ConnectRetryUnitDelay { get; set; } = TimeSpan.FromSeconds(1);

        private async Task ConnectWithDelay(CancellationToken cancellationToken)
        {
            try
            {
                var delayCounter = 1;
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        if (await eventSubWebsocketClient.ConnectAsync()) return;
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception)
                    {
                        //Ignore
                    }
                    delayCounter *= 2;
                    if (delayCounter > 30)
                    {
                        delayCounter = 30;
                    }
                    await Task.Delay(ConnectRetryUnitDelay * delayCounter, cancellationToken);
                    logger.LogError("Twitch Websocket connected failed! Attempting again in {delayCounter} seconds.", delayCounter);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Expected during shutdown.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception when trying to connect after being reconnect failed.");
            }
        }


        internal async Task OnWebsocketConnected(object? _, WebsocketConnectedEventArgs e)
        {
            logger.LogInformation("Twitch Websocket connected");
            if (e.IsRequestedReconnect) return;
            try
            {
                if (await twitchService.SubscribeToAllTheStuffs(eventSubWebsocketClient.SessionId))
                {
                    logger.LogInformation("Subscribed to events");
                    KeepAliveTimer = e.KeepAliveTimeout;
                    JoinTimer?.Dispose();
                    JoinTimer = timeProvider.CreateTimer(CheckWebsocketStatus, this, KeepAliveTimer, KeepAliveTimer);
                    await twitchVoteService.SyncAsync();
                }
                else
                {
                    logger.LogError("Failed to subscribe to events");
                    await Reconnect(_lifetimeCts?.Token ?? CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error subscribing to the events");
                await Reconnect(_lifetimeCts?.Token ?? CancellationToken.None);
            }
        }

        // async void cause timer does not support Tasks
        internal async void CheckWebsocketStatus(object? state)
        {
            try
            {
                if (KeepAliveTimer == TimeSpan.MinValue) return;
                //Double the time, the library should handle it before then
                if (LastMessageReceived + (KeepAliveTimer * 2) < timeProvider.GetLocalNow() &&
                    twitchService.IsServiceUp())
                {
                    logger.LogWarning("Websocket not receiving messages for {KeepAliveTimer} seconds, reconnecting", KeepAliveTimer.TotalSeconds * 2);
                    await Reconnect(_lifetimeCts?.Token ?? CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error checking websocket status");
            }
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting Twitch Websocket");
            _lifetimeCts?.Cancel();
            _lifetimeCts?.Dispose();
            _lifetimeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            eventSubWebsocketClient.WebsocketConnected += OnWebsocketConnected;
            eventSubWebsocketClient.WebsocketDisconnected += OnWebsocketDisconnected;
            eventSubWebsocketClient.WebsocketReconnected += OnWebsocketReconnected;
            eventSubWebsocketClient.ErrorOccurred += OnErrorOccurred;

            eventSubWebsocketClient.ChannelFollow += OnChannelFollow;
            eventSubWebsocketClient.ChannelCheer += OnChannelCheer;
            eventSubWebsocketClient.ChannelSubscribe += OnChannelSubscription;
            eventSubWebsocketClient.ChannelSubscriptionGift += OnChannelSubscriptionGift;
            eventSubWebsocketClient.ChannelSubscriptionEnd += OnChannelSubscriptionEnd;
            eventSubWebsocketClient.ChannelSubscriptionMessage += OnChannelSubscriptionRenewal;
            eventSubWebsocketClient.ChannelPointsCustomRewardRedemptionAdd += OnChannelPointRedeemed;
            eventSubWebsocketClient.ChannelRaid += OnChannelRaid;

            eventSubWebsocketClient.ChannelBitsUse += OnChannelBitsUse;
            eventSubWebsocketClient.ChannelCustomPowerUpRedemptionAdd += OnCustomPowerUpRedeemed;

            eventSubWebsocketClient.StreamOnline += OnStreamOnline;
            eventSubWebsocketClient.StreamOffline += OnStreamOffline;
            eventSubWebsocketClient.ChannelBan += OnChannelBan;
            eventSubWebsocketClient.ChannelUnban += OnChannelUnBan;

            eventSubWebsocketClient.ChannelPollBegin += OnChannelPollBegin;
            eventSubWebsocketClient.ChannelPollProgress += OnChannelPollProgress;
            eventSubWebsocketClient.ChannelPollEnd += OnChannelPollEnd;
            eventSubWebsocketClient.ChannelPredictionBegin += OnChannelPredictionBegin;
            eventSubWebsocketClient.ChannelPredictionProgress += OnChannelPredictionProgress;
            eventSubWebsocketClient.ChannelPredictionLock += OnChannelPredictionLock;
            eventSubWebsocketClient.ChannelPredictionEnd += OnChannelPredictionEnd;

            eventSubWebsocketClient.ChannelAdBreakBegin += ChannelAdBreakBegin;
            eventSubWebsocketClient.ChannelChatMessage += ChannelChatMessage;
            eventSubWebsocketClient.ChannelChatNotification += OnChannelChatNotification;
            eventSubWebsocketClient.ChannelSuspiciousUserMessage += ChannelSuspiciousUserMessage;
            eventSubWebsocketClient.ChannelChatMessageDelete += ChannelChatMessageDelete;
            eventSubWebsocketClient.MessageReceived += MessageReceived;
            eventService.IsOnline = await twitchService.IsStreamOnline();
            
            await Connect(_lifetimeCts.Token);
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopping Twitch Websocket");
            _lifetimeCts?.Cancel();

            await eventSubWebsocketClient.DisconnectAsync();
            eventSubWebsocketClient.WebsocketConnected -= OnWebsocketConnected;
            eventSubWebsocketClient.WebsocketDisconnected -= OnWebsocketDisconnected;
            eventSubWebsocketClient.WebsocketReconnected -= OnWebsocketReconnected;
            eventSubWebsocketClient.ErrorOccurred -= OnErrorOccurred;

            eventSubWebsocketClient.ChannelFollow -= OnChannelFollow;
            eventSubWebsocketClient.ChannelCheer -= OnChannelCheer;
            eventSubWebsocketClient.ChannelSubscribe -= OnChannelSubscription;
            eventSubWebsocketClient.ChannelSubscriptionGift -= OnChannelSubscriptionGift;
            eventSubWebsocketClient.ChannelSubscriptionEnd -= OnChannelSubscriptionEnd;
            eventSubWebsocketClient.ChannelSubscriptionMessage -= OnChannelSubscriptionRenewal;
            eventSubWebsocketClient.ChannelPointsCustomRewardRedemptionAdd -= OnChannelPointRedeemed;
            eventSubWebsocketClient.ChannelRaid -= OnChannelRaid;

            eventSubWebsocketClient.StreamOnline -= OnStreamOnline;
            eventSubWebsocketClient.StreamOffline -= OnStreamOffline;
            eventSubWebsocketClient.ChannelBan -= OnChannelBan;
            eventSubWebsocketClient.ChannelUnban -= OnChannelUnBan;

            eventSubWebsocketClient.ChannelBitsUse -= OnChannelBitsUse;
            eventSubWebsocketClient.ChannelCustomPowerUpRedemptionAdd -= OnCustomPowerUpRedeemed;
            eventSubWebsocketClient.ChannelPollBegin -= OnChannelPollBegin;
            eventSubWebsocketClient.ChannelPollProgress -= OnChannelPollProgress;
            eventSubWebsocketClient.ChannelPollEnd -= OnChannelPollEnd;
            eventSubWebsocketClient.ChannelPredictionBegin -= OnChannelPredictionBegin;
            eventSubWebsocketClient.ChannelPredictionProgress -= OnChannelPredictionProgress;
            eventSubWebsocketClient.ChannelPredictionLock -= OnChannelPredictionLock;
            eventSubWebsocketClient.ChannelPredictionEnd -= OnChannelPredictionEnd;

            eventSubWebsocketClient.ChannelAdBreakBegin -= ChannelAdBreakBegin;
            eventSubWebsocketClient.ChannelChatMessage -= ChannelChatMessage;
            eventSubWebsocketClient.ChannelChatNotification -= OnChannelChatNotification;
            eventSubWebsocketClient.ChannelSuspiciousUserMessage -= ChannelSuspiciousUserMessage;
            eventSubWebsocketClient.ChannelChatMessageDelete -= ChannelChatMessageDelete;
            eventSubWebsocketClient.MessageReceived -= MessageReceived;

            JoinTimer?.Dispose();
            JoinTimer = null;
            KeepAliveTimer = TimeSpan.MinValue;
            Reconnecting = false;

            _lifetimeCts?.Dispose();
            _lifetimeCts = null;
        }

        [GeneratedRegex(@"[^\u0000-\u00FF]+")]
        internal static partial Regex MessageRegex();
    }
}
