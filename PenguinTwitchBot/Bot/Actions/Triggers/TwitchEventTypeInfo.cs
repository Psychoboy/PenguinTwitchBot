using PenguinTwitchBot.Bot.Overlay.TwitchVotes;
using System.ComponentModel;
using System.Globalization;

namespace PenguinTwitchBot.Bot.Actions.Triggers
{
    /// <summary>
    /// Provides information about available Twitch events and their configurations
    /// </summary>
    public static class TwitchEventTypeInfo
    {
        public static List<TwitchEventInfo> GetAvailableEvents()
        {
            var events = new List<TwitchEventInfo>
            {
                new TwitchEventInfo
                {
                    Name = "ChannelFollow",
                    DisplayName = "Channel Follow",
                    Description = "Triggers when someone follows the channel",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Username", "DisplayName", "User", "FollowDate"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelCheer",
                    DisplayName = "Channel Cheer",
                    Description = "Triggers when someone cheers bits",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "MinAmount", "MaxAmount" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "DisplayName", "User", "Message", "Amount", "IsAnonymous"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelSubscribe",
                    DisplayName = "Channel Subscribe",
                    Description = "Triggers when someone subscribes (new subscription)",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "SubscriptionTiers", "ExcludeGiftedSubs" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "DisplayName", "User", "Tier", "IsGift", "HadPreviousSub"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelSubscriptionMessage",
                    DisplayName = "Channel Subscription Renewal",
                    Description = "Triggers when someone renews their subscription",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "SubscriptionTiers" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "DisplayName", "User", "Count", "Streak", "Tier", "Message", "HadPreviousSub"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelSubscriptionGift",
                    DisplayName = "Channel Subscription Gift",
                    Description = "Triggers when someone gifts subscriptions",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "MinGiftAmount", "MaxGiftAmount" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "DisplayName", "User", "GiftAmount", "TotalGifted"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelSubscriptionEnd",
                    DisplayName = "Channel Subscription End",
                    Description = "Triggers when a subscription ends",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "User"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelPointsCustomRewardRedemptionAdd",
                    DisplayName = "Channel Point Redemption",
                    Description = "Triggers when someone redeems a channel point reward",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "RewardTitles" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Sender", "Username", "DisplayName", "User", "Title", "RewardName", "UserInput", "Message"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelRaid",
                    DisplayName = "Channel Raid",
                    Description = "Triggers when the channel is raided",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "MinViewers", "MaxViewers" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "DisplayName", "User", "NumberOfViewers", "Viewers"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "StreamOnline",
                    DisplayName = "Stream Online",
                    Description = "Triggers when the stream goes online",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "EventType", "Timestamp"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "StreamOffline",
                    DisplayName = "Stream Offline",
                    Description = "Triggers when the stream goes offline",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "EventType", "Timestamp"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelBan",
                    DisplayName = "Channel Ban",
                    Description = "Triggers when someone is banned",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "User", "IsUnBan", "BanEndsAt"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelUnban",
                    DisplayName = "Channel Unban",
                    Description = "Triggers when someone is unbanned",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "User", "IsUnBan"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelAdBreakBegin",
                    DisplayName = "Ad Break Begin",
                    Description = "Triggers when an ad break begins",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "IsAutomatic", "MinAdDuration", "MaxAdDuration" },
                    AvailableVariables = new List<string>
                    {
                        "Length", "Automatic", "StartedAt"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PollBegin,
                    DisplayName = "Poll Started",
                    Description = "Triggers when a Twitch poll starts",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalVotes", "Leader", "LeaderVotes", "LeaderPercent", "IsTie", "Option1", "Option1Votes", "Option1Percent"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PollEndingSoon,
                    DisplayName = "Poll Ending Soon",
                    Description = "Triggers a set number of seconds before a Twitch poll closes",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "SecondsRemaining" },
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalVotes", "Leader", "LeaderVotes", "LeaderPercent", "IsTie", "Option1", "Option1Votes", "Option1Percent", "SecondsRemaining"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PollLeadChanged,
                    DisplayName = "Poll Lead Changed",
                    Description = "Triggers when another choice takes the lead in a Twitch poll",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalVotes", "Leader", "LeaderVotes", "LeaderPercent", "IsTie", "Option1", "Option1Votes", "Option1Percent", "PreviousLeader"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PollEnd,
                    DisplayName = "Poll Ended",
                    Description = "Triggers when a Twitch poll ends",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "EndStatuses" },
                    AvailableVariables = new List<string>
                    {
                        "Title", "Status", "OptionCount", "DurationSeconds", "TotalVotes", "Leader", "LeaderVotes", "LeaderPercent", "Winner", "WinnerVotes", "WinnerPercent", "IsTie", "Option1", "Option1Votes", "Option1Percent"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PredictionBegin,
                    DisplayName = "Prediction Started",
                    Description = "Triggers when a Twitch prediction starts",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalPoints", "TotalUsers", "Leader", "LeaderPoints", "LeaderPercent", "IsTie", "Option1", "Option1Points", "Option1Percent"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PredictionEndingSoon,
                    DisplayName = "Prediction Ending Soon",
                    Description = "Triggers a set number of seconds before a Twitch prediction locks",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "SecondsRemaining" },
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalPoints", "TotalUsers", "Leader", "LeaderPoints", "LeaderPercent", "IsTie", "Option1", "Option1Points", "Option1Percent", "SecondsRemaining"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PredictionLeadChanged,
                    DisplayName = "Prediction Lead Changed",
                    Description = "Triggers when another outcome takes the lead in a Twitch prediction",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalPoints", "TotalUsers", "Leader", "LeaderPoints", "LeaderPercent", "IsTie", "Option1", "Option1Points", "Option1Percent", "PreviousLeader"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PredictionLock,
                    DisplayName = "Prediction Locked",
                    Description = "Triggers when a Twitch prediction stops taking entries",
                    SupportsFiltering = false,
                    AvailableVariables = new List<string>
                    {
                        "Title", "OptionCount", "DurationSeconds", "TotalPoints", "TotalUsers", "Leader", "LeaderPoints", "LeaderPercent", "IsTie", "Option1", "Option1Points", "Option1Percent"
                    }
                },
                new TwitchEventInfo
                {
                    Name = TwitchVoteEvents.PredictionEnd,
                    DisplayName = "Prediction Ended",
                    Description = "Triggers when a Twitch prediction is resolved or cancelled",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "EndStatuses" },
                    AvailableVariables = new List<string>
                    {
                        "Title", "Status", "OptionCount", "DurationSeconds", "TotalPoints", "TotalUsers", "Leader", "LeaderPoints", "LeaderPercent", "Winner", "WinnerPoints", "WinnerPercent", "IsTie", "Option1", "Option1Points", "Option1Percent"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelBitsUse",
                    DisplayName = "Channel Bits Use",
                    Description = "Triggers when someone uses Bits (cheer, power-up, or custom power-up)",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "MinAmount", "MaxAmount", "BitsTypes", "PowerUpTypes", "CustomPowerUpTitles", "CustomPowerUpRewardIds" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "DisplayName", "User", "Amount", "Bits", "Message", "Type",
                        "IsPowerUp", "PowerUpType", "IsCustomPowerUp", "CustomPowerUpTitle",
                        "CustomPowerUpRewardId", "HasBitsMessage"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelCustomPowerUpRedemptionAdd",
                    DisplayName = "Custom Power-up Redemption",
                    Description = "Triggers when someone redeems one of your custom Power-ups",
                    SupportsFiltering = true,
                    FilterOptions = new List<string> { "MinAmount", "MaxAmount", "CustomPowerUpTitles", "CustomPowerUpRewardIds" },
                    AvailableVariables = new List<string>
                    {
                        "UserId", "Name", "Username", "DisplayName", "User", "CustomPowerUpTitle", "CustomPowerUpRewardId",
                        "CustomPowerUpPrompt", "RedemptionId", "Amount", "Bits", "UserInput", "Message"
                    }
                },
                new TwitchEventInfo
                {
                    Name = "ChannelChatNotification",
                    DisplayName = "Channel Chat Notification",
                    Description = "Triggers on chat notification events (sub, resub, raid, watch streak, announcement, etc.)",
                    SupportsFiltering = true,
                    FilterOptions = new List<string>
                    {
                        "NoticeTypes",
                        "SubTiers",
                        "MinWatchStreak", "MaxWatchStreak",
                        "MinRaidViewers", "MaxRaidViewers",
                        "MinCumulativeMonths", "MaxCumulativeMonths",
                        "MinCommunityGiftCount", "MaxCommunityGiftCount",
                        "MinCharityAmount", "MaxCharityAmount",
                        "MinBitsBadgeTier", "MaxBitsBadgeTier",
                        "AnnouncementColors"
                    },
                    AvailableVariables = new List<string>
                    {
                        // Common
                        "UserId", "Name", "DisplayName", "User", "IsAnonymous", "NoticeType", "SystemMessage", "Message",
                        // Sub
                        "Sub.SubTier", "Sub.DurationMonths", "Sub.IsPrime",
                        // Resub
                        "Resub.CumulativeMonths", "Resub.DurationMonths", "Resub.StreakMonths", "Resub.SubTier",
                        "Resub.IsPrime", "Resub.IsGift", "Resub.GifterIsAnonymous", "Resub.GifterUserId", "Resub.GifterUserName", "Resub.GifterUserLogin",
                        // SubGift
                        "SubGift.SubTier", "SubGift.DurationMonths", "SubGift.CumulativeTotal",
                        "SubGift.RecipientUserId", "SubGift.RecipientUserName", "SubGift.RecipientUserLogin", "SubGift.CommunityGiftId",
                        // CommunitySubGift
                        "CommunitySubGift.Id", "CommunitySubGift.SubTier", "CommunitySubGift.Total", "CommunitySubGift.CumulativeTotal",
                        // GiftPaidUpgrade
                        "GiftPaidUpgrade.GifterIsAnonymous", "GiftPaidUpgrade.GifterUserId", "GiftPaidUpgrade.GifterUserName", "GiftPaidUpgrade.GifterUserLogin",
                        // PrimePaidUpgrade
                        "PrimePaidUpgrade.SubTier",
                        // Raid
                        "Raid.UserId", "Raid.UserName", "Raid.UserLogin", "Raid.ViewerCount", "Raid.ProfileImageUrl",
                        // PayItForward
                        "PayItForward.GifterIsAnonymous", "PayItForward.GifterUserId", "PayItForward.GifterUserName", "PayItForward.GifterUserLogin",
                        "PayItForward.RecipientUserId", "PayItForward.RecipientUserName", "PayItForward.RecipientUserLogin",
                        // Announcement
                        "Announcement.Color",
                        // CharityDonation
                        "CharityDonation.CharityName", "CharityDonation.AmountValue",
                        "CharityDonation.AmountDecimalPlaces", "CharityDonation.AmountCurrency",
                        // BitsBadgeTier
                        "BitsBadgeTier.Tier",
                        // WatchStreak
                        "WatchStreak.StreakCount", "WatchStreak.ChannelPointsAwarded"
                    }
                }
            };

            // Sort by DisplayName alphabetically
            return events.OrderBy(e => e.DisplayName).ToList();
        }

        public static TwitchEventInfo? GetEventInfo(string eventName)
        {
            return GetAvailableEvents().FirstOrDefault(e => 
                e.Name.Equals(eventName, StringComparison.OrdinalIgnoreCase));
        }
    }

    public class TwitchEventInfo : IEquatable<TwitchEventInfo>
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool SupportsFiltering { get; set; }
        public List<string> FilterOptions { get; set; } = new();
        public List<string> AvailableVariables { get; set; } = new();

        public bool Equals(TwitchEventInfo? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return Name == other.Name;
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as TwitchEventInfo);
        }

        public override int GetHashCode()
        {
            return Name.GetHashCode();
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }
}
