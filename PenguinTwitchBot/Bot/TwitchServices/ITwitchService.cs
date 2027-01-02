using PenguinTwitchBot.TwitchApi.Models.Bits;
using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;
using PenguinTwitchBot.TwitchApi.Models.Channels;
using PenguinTwitchBot.TwitchApi.Models.Chat;
using PenguinTwitchBot.TwitchApi.Models.Clips;
using PenguinTwitchBot.TwitchApi.Models.Games;
using PenguinTwitchBot.TwitchApi.Models.Moderation;
using PenguinTwitchBot.TwitchApi.Models.Schedule;
using PenguinTwitchBot.TwitchApi.Models.Subscriptions;
using PenguinTwitchBot.TwitchApi.Models.Users;

namespace PenguinTwitchBot.Bot.TwitchServices
{
    public sealed record BroadcasterSubscriptionsSnapshot(
        List<Subscription> Subscriptions,
        int Total,
        int Points);

    public interface ITwitchService
    {
        Task Announcement(string message);
        Task<List<TwitchModels.OnlineStream>> AreStreamsOnline(List<string> userIds);
        Task<List<TwitchModels.OnlineStream>?> TryAreStreamsOnlineAsync(List<string> userIds);
        Task<List<Subscription>> GetAllSubscriptions();
        Task<BroadcasterSubscriptionsSnapshot> GetBroadcasterSubscriptionsSnapshotAsync(CancellationToken cancellationToken = default);
        Task<List<Follower>> GetAllFollowersAsync(IProgress<Core.FollowerSyncProgress>? progress = null, CancellationToken cancellationToken = default);
        Task<string?> GetBotUserId();
        Task<string?> GetBroadcasterUserId();
        Task<string> GetCurrentGame();
        Task<string> GetCurrentGame(string userId);
        Task<string> GetStreamThumbnail();
        Task<string> GetStreamTitle();
        Task<User?> GetUserByName(string user);
        Task<User?> GetUserById(string userId);
        Task<Follower?> GetUserFollow(string userId);
        Task<string?> GetUserId(string user);
        Task<int> GetViewerCount();
        Task<bool> IsStreamOnline();
        Task<bool> IsStreamOnline(string userId);
        Task<bool> IsUserMod(string user);
        Task<bool> IsUserSub(string user);
        Task<bool> RaidStreamer(string userId);
        Task<ShoutoutResponseEnum> ShoutoutStreamer(string userId);
        Task<DateTime> StreamStartedAt();
        Task<bool> SubscribeToAllTheStuffs(string sessionId);
        Task TimeoutUser(string name, string reason, int? length);
        Task<bool> ValidateAndRefreshToken();
        Task<List<BannedUser>> GetAllBannedViewers();
        bool IsServiceUp();
        TwitchServiceStatus GetStatus();
        event EventHandler<TwitchServiceStatus>? ServiceStatusChanged;
        Task<IEnumerable<Chatter>> GetCurrentChatters();
        Task<IEnumerable<ChannelPointReward>> GetChannelPointRewards();
        Task<IReadOnlyList<CustomPowerUpReward>> GetCustomPowerUps();
        Task<bool> UpdateChannelPointReward(string rewardId, UpdateCustomRewardRequest request);
        Task<IEnumerable<ChannelPointReward>> GetChannelPointRewards(bool onlyManageable);
        Task CreateChannelPointReward(CreateChannelPointRewardRequest request);
        Task<bool> DeleteChannelPointReward(string rewardId);
        Task<bool> WillBePermittedByAutomod(string message);
        Task<ChannelPointReward?> GetCustomReward(string id);
        void SetAccessToken(string accessToken);
        Task<ChannelStreamSchedule?> GetStreamSchedule();
        Task<List<Clip>> GetFeaturedClips(string user);
        Task<List<Clip>> GetClips(string user);
        Task<List<Clip>> GetClip(string clipId);
        Task<ChannelInformation?> GetChannelInfo(string userId);
        Task<Game?> GetGameInfo(string gameId);
        Task<List<User?>?> GetUsers(List<string> userNames);
        Task<Dictionary<string, User>> GetUsersByIdsAsync(IEnumerable<string> userIds);
        Task<Dictionary<string, User>> GetUsersByLoginsAsync(IEnumerable<string> logins);
        Task<List<ChannelEditor>?> GetEditors();
        Task<List<ChannelVip>?> GetVips();
        Task<bool> RemoveVip(string userId);
        Task<List<PenguinTwitchBot.TwitchApi.Models.Moderation.Moderator>?> GetModerators();
        Task DeleteMessage(string messageId);
        Task SendMesssageAsStreamer(string message);
        Task<string> GetUserBio(string userId);
        Task<string> GetUserStreamTitle(string userId);
        /// <summary>
        /// Returns a flat dictionary mapping "setId/versionId" to the badge image URL (1x).
        /// Combines global and channel-specific badges; channel badges override globals.
        /// </summary>
        Task<Dictionary<string, string>> GetChatBadgesAsync();
        /// <summary>
        /// Returns a flat dictionary mapping native Twitch emote name to its image URL (1x).
        /// Combines global and channel-specific emotes; channel emotes override globals.
        /// </summary>
        Task<Dictionary<string, string>> GetChatEmotesAsync();
        Task<Dictionary<string, string>> GetPublicChatEmotesAsync() => Task.FromResult(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        Task<Dictionary<string, string>> GetUserAuthorizedEmotesAsync(string userAccessToken, string userId) => Task.FromResult(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        Task<HashSet<string>> GetBroadcasterChannelEmoteNamesAsync() => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        Task<string?> GetBroadcasterProfileImageUrl();
        Task<List<TwitchModels.StreamTeamMember>> GetStreamTeamMembersAsync();
        Task<TwitchApi.Models.Polls.Poll?> GetLatestPollAsync();
        Task<TwitchApi.Models.Predictions.Prediction?> GetLatestPredictionAsync();
    }
}