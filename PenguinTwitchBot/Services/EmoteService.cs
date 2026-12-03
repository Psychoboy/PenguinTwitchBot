using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.Auth;

namespace PenguinTwitchBot.Services;

public sealed record ViewerEmoteRefreshResult(bool Success, bool NeedsRelogin, bool RateLimited, int EmoteCount, string Message);

public interface IEmoteService
{
    /// <summary>
    /// Returns a flat map of emoteName → image URL for native Twitch emotes (global +
    /// channel-specific) plus BTTV, FFZ and 7TV emotes. Cached results remain available
    /// until a refresh replaces them.
    /// </summary>
    Task<Dictionary<string, string>> GetEmotesAsync();

    /// <summary>
    /// Fetches the latest emotes and atomically replaces the cached result.
    /// Existing cached results remain available while the refresh is in progress.
    /// </summary>
    Task<Dictionary<string, string>> RefreshEmotesAsync();

    /// <summary>
    /// Looks up an emote image URL by name (case-insensitive).
    /// If not found in cache and channel emotes may not have loaded yet, forces a refresh.
    /// </summary>
    Task<string?> ResolveEmoteUrlAsync(string emoteName);

    /// <summary>
    /// Tracks an emote seen in Twitch chat or EventSub message fragments so it is available
    /// immediately in memory without requiring an API fetch.
    /// </summary>
    void TrackEmote(string name, string url);

    /// <summary>
    /// Returns the emotes a specific logged-in viewer is authorized to use:
    /// free BTTV/FFZ/7TV channel+global emotes, Twitch global emotes, the broadcaster's follower emotes,
    /// plus that viewer's own cached Twitch emotes (if loaded via user:read:emotes).
    /// Never includes other viewers' chat-tracked emotes or unowned paid subscriber emotes.
    /// </summary>
    Task<Dictionary<string, string>> GetEmotesForViewerAsync(string? userId) => GetEmotesAsync();

    /// <summary>
    /// Resolves a single emote name strictly against the emotes the specified viewer is authorized to use.
    /// </summary>
    Task<string?> ResolveEmoteUrlForViewerAsync(string? userId, string emoteName) => ResolveEmoteUrlAsync(emoteName);

    /// <summary>
    /// Raised when a specific viewer's authorized Twitch emotes have been refreshed (e.g. after subscribing or manual refresh).
    /// </summary>
    event Action<string>? ViewerEmotesUpdated
    {
        add { }
        remove { }
    }

    /// <summary>
    /// Fetches and caches a viewer's authorized Twitch emotes using their OAuth access token.
    /// </summary>
    Task RefreshViewerEmotesAsync(string userId, string userAccessToken, string? refreshToken = null, int expiresInSeconds = 14400) => Task.CompletedTask;

    /// <summary>
    /// Refreshes a viewer's authorized Twitch emotes using their stored OAuth token (refreshing the token if expired).
    /// </summary>
    Task<ViewerEmoteRefreshResult> RefreshViewerEmotesFromStoredTokenAsync(string userId, bool bypassRateLimit = false) =>
        Task.FromResult(new ViewerEmoteRefreshResult(false, true, false, 0, "Please log out and back in once to sync your Twitch sub emotes."));

    /// <summary>
    /// Returns true if personal Twitch emotes have been cached for the given viewer.
    /// </summary>
    bool HasViewerEmotesCached(string? userId) => false;

    /// <summary>
    /// Returns true if an OAuth session is already tracked in memory for the given viewer.
    /// </summary>
    bool HasViewerSession(string? userId) => false;

    /// <summary>
    /// Re-hydrates a viewer's OAuth session from their encrypted persistent auth cookie after a restart
    /// and triggers a background emote sync if their emotes are not yet cached.
    /// </summary>
    void SeedViewerSessionFromCookie(string userId, string accessToken, string? refreshToken, DateTime? expiresAtUtc) { }

    /// <summary>
    /// Returns a priority map for emote names belonging to the broadcaster's channel:
    /// 2 = broadcaster's native Twitch channel emotes, 1 = channel BTTV/FFZ/7TV emotes.
    /// </summary>
    Task<Dictionary<string, int>> GetChannelEmotePrioritiesAsync() => Task.FromResult(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
}

/// <summary>
/// Fetches and caches native Twitch emotes plus third-party (BTTV/FFZ/7TV) emotes,
/// shared by the chat overlay and any UI that needs to preview messages containing emotes.
/// </summary>
public class EmoteService(
    ITwitchService twitchService,
    IMemoryCache memoryCache,
    IHttpClientFactory httpClientFactory,
    ILogger<EmoteService> logger,
    IAuthClient? authClient = null,
    IConfiguration? configuration = null) : IEmoteService
{
    private const string EmoteCacheKey = "chat_emotes_v1";
    private const string PublicEmoteCacheKey = "public_viewer_emotes_v1";
    private const string ChannelEmotePrioritiesCacheKey = "channel_emote_priorities_v1";
    private const string ViewerEmoteCachePrefix = "viewer_twitch_emotes_v1:";
    private static readonly TimeSpan ViewerEmoteCacheDuration = TimeSpan.FromHours(24);
    private static readonly TimeSpan PeriodicViewerEmoteRefreshInterval = TimeSpan.FromHours(2);
    private static readonly TimeSpan ManualViewerEmoteRefreshCooldown = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EmptyEmoteCacheDuration = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _fetchLock = new(1, 1);
    private readonly SemaphoreSlim _publicFetchLock = new(1, 1);
    private readonly ConcurrentDictionary<string, ViewerOAuthSession> _viewerSessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _viewerRefreshLocks = new(StringComparer.OrdinalIgnoreCase);

    private sealed class ViewerOAuthSession
    {
        public string AccessToken { get; set; } = string.Empty;
        public string? RefreshToken { get; set; }
        public DateTime TokenExpiresAtUtc { get; set; }
        public DateTime LastEmoteRefreshUtc { get; set; }
    }

    public event Action<string>? ViewerEmotesUpdated;
    private readonly ConcurrentDictionary<string, string> _chatTrackedEmotes = new(StringComparer.OrdinalIgnoreCase);
    private long _chatTrackedVersion;
    private Dictionary<string, string>? _lastMergedSource;
    private long _lastMergedVersion = -1;
    private Dictionary<string, string>? _lastMergedResult;
    private readonly Lock _mergeLock = new();
    private string? _cachedChannelId;

    public void TrackEmote(string name, string url)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) return;
        var cleanName = name.Trim();
        var cleanUrl = url.Trim();
        if (_chatTrackedEmotes.TryGetValue(cleanName, out var existing) && string.Equals(existing, cleanUrl, StringComparison.Ordinal))
        {
            return;
        }
        _chatTrackedEmotes[cleanName] = cleanUrl;
        Interlocked.Increment(ref _chatTrackedVersion);
    }

    public Task<Dictionary<string, string>> GetEmotesAsync() => GetEmotesCoreAsync(forceRefresh: false);

    public Task<Dictionary<string, string>> RefreshEmotesAsync() => GetEmotesCoreAsync(forceRefresh: true);

    public bool HasViewerEmotesCached(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) &&
        memoryCache.TryGetValue($"{ViewerEmoteCachePrefix}{userId.Trim()}", out Dictionary<string, string>? cached) &&
        cached != null &&
        cached.Count > 0;

    public bool HasViewerSession(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) && _viewerSessions.ContainsKey(userId.Trim());

    public void SeedViewerSessionFromCookie(string userId, string accessToken, string? refreshToken, DateTime? expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(accessToken))
        {
            return;
        }

        var key = userId.Trim();
        var added = _viewerSessions.TryAdd(key, new ViewerOAuthSession
        {
            AccessToken = accessToken,
            RefreshToken = string.IsNullOrWhiteSpace(refreshToken) ? null : refreshToken,
            TokenExpiresAtUtc = expiresAtUtc ?? DateTime.UtcNow.AddMinutes(-1),
            LastEmoteRefreshUtc = DateTime.MinValue
        });

        if (added && !HasViewerEmotesCached(key))
        {
            _ = Task.Run(() => RefreshViewerEmotesFromStoredTokenAsync(key, bypassRateLimit: true));
        }
    }

    public async Task RefreshViewerEmotesAsync(string userId, string userAccessToken, string? refreshToken = null, int expiresInSeconds = 14400)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(userAccessToken))
        {
            return;
        }

        var key = userId.Trim();
        var userLock = _viewerRefreshLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync();
        try
        {
            var session = _viewerSessions.GetOrAdd(key, _ => new ViewerOAuthSession());
            session.AccessToken = userAccessToken;
            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                session.RefreshToken = refreshToken;
            }
            session.TokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresInSeconds - 60));
        }
        finally
        {
            userLock.Release();
        }

        await RefreshViewerEmotesFromStoredTokenAsync(key, bypassRateLimit: true);
    }

    public async Task<ViewerEmoteRefreshResult> RefreshViewerEmotesFromStoredTokenAsync(string userId, bool bypassRateLimit = false)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new ViewerEmoteRefreshResult(false, true, false, 0, "Please log in with Twitch first.");
        }

        var key = userId.Trim();
        if (!_viewerSessions.TryGetValue(key, out var session) || string.IsNullOrWhiteSpace(session.AccessToken))
        {
            return new ViewerEmoteRefreshResult(false, true, false, 0, "Log out and back in once to sync your personal Twitch emotes.");
        }

        var userLock = _viewerRefreshLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync();
        try
        {
            if (!bypassRateLimit && (DateTime.UtcNow - session.LastEmoteRefreshUtc) < ManualViewerEmoteRefreshCooldown)
            {
                var waitSec = Math.Max(1, (int)Math.Ceiling((ManualViewerEmoteRefreshCooldown - (DateTime.UtcNow - session.LastEmoteRefreshUtc)).TotalSeconds));
                return new ViewerEmoteRefreshResult(false, false, true, 0, $"Emotes were just refreshed. Try again in {waitSec}s.");
            }

            // Refresh OAuth access token if expired and we have a refresh token
            if (DateTime.UtcNow >= session.TokenExpiresAtUtc && !string.IsNullOrWhiteSpace(session.RefreshToken) && authClient != null && configuration != null)
            {
                try
                {
                    var clientId = configuration["twitchClientId"];
                    var clientSecret = configuration["twitchClientSecret"];
                    if (!string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(clientSecret))
                    {
                        var refreshed = await authClient.RefreshAuthTokenAsync(session.RefreshToken, clientSecret, clientId);
                        if (!string.IsNullOrWhiteSpace(refreshed.AccessToken))
                        {
                            session.AccessToken = refreshed.AccessToken;
                            if (!string.IsNullOrWhiteSpace(refreshed.RefreshToken))
                            {
                                session.RefreshToken = refreshed.RefreshToken;
                            }
                            session.TokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, refreshed.ExpiresIn - 60));
                        }
                    }
                }
                catch (HttpRequestException httpEx) when (httpEx.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Unauthorized)
                {
                    logger.LogWarning(httpEx, "Viewer OAuth refresh token rejected for {UserId}; re-login required", key);
                    _viewerSessions.TryRemove(key, out _);
                    return new ViewerEmoteRefreshResult(false, true, false, 0, "Your Twitch emote session expired. Please log out and back in to re-sync your personal emotes.");
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Could not refresh OAuth token for viewer {UserId}", key);
                }
            }

            session.LastEmoteRefreshUtc = DateTime.UtcNow;
            var userEmotes = await twitchService.GetUserAuthorizedEmotesAsync(session.AccessToken, key);

            if (userEmotes.Count > 0)
            {
                var cacheKey = $"{ViewerEmoteCachePrefix}{key}";
                memoryCache.Set(cacheKey, userEmotes, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = ViewerEmoteCacheDuration,
                    Size = Math.Max(1, userEmotes.Count)
                });
                logger.LogInformation("Cached {Count} authorized Twitch emotes for viewer {UserId}", userEmotes.Count, key);
                ViewerEmotesUpdated?.Invoke(key);
                return new ViewerEmoteRefreshResult(true, false, false, userEmotes.Count, $"Refreshed {userEmotes.Count} Twitch emotes!");
            }

            return new ViewerEmoteRefreshResult(false, false, false, 0, "Could not load personal Twitch emotes right now. Showing global and follower emotes.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not refresh authorized Twitch emotes for viewer {UserId}; falling back to public/follower emotes", key);
            return new ViewerEmoteRefreshResult(false, false, false, 0, "Could not refresh Twitch emotes right now. Showing global and follower emotes.");
        }
        finally
        {
            userLock.Release();
        }
    }

    public async Task<Dictionary<string, string>> GetEmotesForViewerAsync(string? userId)
    {
        var publicEmotes = await GetPublicEmotesCoreAsync();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new Dictionary<string, string>(publicEmotes, StringComparer.OrdinalIgnoreCase);
        }

        var key = userId.Trim();
        var cacheKey = $"{ViewerEmoteCachePrefix}{key}";
        var hasCached = memoryCache.TryGetValue(cacheKey, out Dictionary<string, string>? viewerTwitchEmotes)
            && viewerTwitchEmotes != null
            && viewerTwitchEmotes.Count > 0;

        // If the viewer has a stored OAuth session and either has no cached emotes yet (e.g. cache expired or just re-hydrated)
        // or hasn't refreshed in 2+ hours, trigger a single throttled background refresh.
        if (_viewerSessions.TryGetValue(key, out var session) &&
            (!hasCached || (DateTime.UtcNow - session.LastEmoteRefreshUtc) >= PeriodicViewerEmoteRefreshInterval))
        {
            _ = Task.Run(() => RefreshViewerEmotesFromStoredTokenAsync(key, bypassRateLimit: false));
        }

        if (!hasCached || viewerTwitchEmotes == null)
        {
            return new Dictionary<string, string>(publicEmotes, StringComparer.OrdinalIgnoreCase);
        }

        var merged = new Dictionary<string, string>(publicEmotes, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, url) in viewerTwitchEmotes)
        {
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(url))
            {
                merged[name] = url;
            }
        }
        return merged;
    }

    public async Task<Dictionary<string, int>> GetChannelEmotePrioritiesAsync()
    {
        if (memoryCache.TryGetValue(ChannelEmotePrioritiesCacheKey, out Dictionary<string, int>? cached) && cached != null)
        {
            return cached;
        }

        var priorities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var channelId = await twitchService.GetBroadcasterUserId();
            var http = httpClientFactory.CreateClient("Emotes");
            var bttvChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ffzChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sevenTvChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var twitchChannelTask = twitchService.GetBroadcasterChannelEmoteNamesAsync();
            await Task.WhenAll(
                FetchBttvChannelAsync(http, bttvChannel, channelId),
                FetchFfzChannelAsync(http, ffzChannel, channelId),
                FetchSevenTvChannelAsync(http, sevenTvChannel, channelId),
                twitchChannelTask);

            // Tier 1: channel BTTV / FFZ / 7TV emotes
            foreach (var k in bttvChannel.Keys) priorities[k] = 1;
            foreach (var k in ffzChannel.Keys) priorities[k] = 1;
            foreach (var k in sevenTvChannel.Keys) priorities[k] = 1;

            // Tier 2: broadcaster's native Twitch channel emotes (always listed first)
            foreach (var k in twitchChannelTask.Result)
            {
                priorities[k] = 2;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not build channel emote priorities");
        }

        var ttl = priorities.Count > 0 ? TimeSpan.FromMinutes(30) : EmptyEmoteCacheDuration;
        memoryCache.Set(ChannelEmotePrioritiesCacheKey, priorities, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl,
            Size = Math.Max(1, priorities.Count)
        });
        return priorities;
    }

    public async Task<string?> ResolveEmoteUrlForViewerAsync(string? userId, string emoteName)
    {
        if (string.IsNullOrWhiteSpace(emoteName))
        {
            return null;
        }

        var allowed = await GetEmotesForViewerAsync(userId);
        return allowed.TryGetValue(emoteName.Trim(), out var url) && !string.IsNullOrWhiteSpace(url)
            ? url
            : null;
    }

    private async Task<Dictionary<string, string>> GetPublicEmotesCoreAsync()
    {
        if (memoryCache.TryGetValue(PublicEmoteCacheKey, out Dictionary<string, string>? cached) && cached != null)
        {
            return cached;
        }

        await _publicFetchLock.WaitAsync();
        try
        {
            if (memoryCache.TryGetValue(PublicEmoteCacheKey, out cached) && cached != null)
            {
                return cached;
            }

            string? channelId = null;
            try
            {
                channelId = await twitchService.GetBroadcasterUserId();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not get broadcaster user ID for public emotes");
            }

            var http = httpClientFactory.CreateClient("Emotes");
            var bttvGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var bttvChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ffzGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ffzChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sevenTvGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sevenTvChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var twitchPublic = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            await Task.WhenAll(
                FetchBttvGlobalAsync(http, bttvGlobal),
                FetchBttvChannelAsync(http, bttvChannel, channelId),
                FetchFfzGlobalAsync(http, ffzGlobal),
                FetchFfzChannelAsync(http, ffzChannel, channelId),
                FetchSevenTvGlobalAsync(http, sevenTvGlobal),
                FetchSevenTvChannelAsync(http, sevenTvChannel, channelId),
                FetchPublicTwitchEmotesAsync(twitchPublic));

            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dict in new[] { bttvGlobal, bttvChannel, ffzGlobal, ffzChannel, sevenTvGlobal, sevenTvChannel, twitchPublic })
            {
                foreach (var kvp in dict)
                {
                    result[kvp.Key] = kvp.Value;
                }
            }

            var ttl = result.Count > 0 ? TimeSpan.FromMinutes(30) : EmptyEmoteCacheDuration;
            memoryCache.Set(PublicEmoteCacheKey, result, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ttl,
                Size = Math.Max(1, result.Count)
            });

            return result;
        }
        finally
        {
            _publicFetchLock.Release();
        }
    }

    private async Task FetchPublicTwitchEmotesAsync(Dictionary<string, string> result)
    {
        try
        {
            var emotes = await twitchService.GetPublicChatEmotesAsync();
            foreach (var (name, url) in emotes)
            {
                result[name] = url;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch public/follower Twitch emotes");
        }
    }

    private async Task<Dictionary<string, string>> GetEmotesCoreAsync(bool forceRefresh)
    {
        if (!forceRefresh && memoryCache.TryGetValue(EmoteCacheKey, out Dictionary<string, string>? cachedEmotes) && cachedEmotes != null)
        {
            return MergeChatTrackedEmotes(cachedEmotes);
        }

        // Cached reads don't take this lock, so they continue using the last complete map
        // while a scheduled or manual refresh is fetching upstream emotes.
        await _fetchLock.WaitAsync();
        try
        {
            if (!forceRefresh && memoryCache.TryGetValue(EmoteCacheKey, out cachedEmotes) && cachedEmotes != null)
            {
                return MergeChatTrackedEmotes(cachedEmotes);
            }

            var channelId = await twitchService.GetBroadcasterUserId();
            var emotes = MergeChatTrackedEmotes(await FetchAllEmotesAsync(channelId));
            var isIncomplete = emotes.Count == 0 || string.IsNullOrEmpty(channelId);

            if (isIncomplete && memoryCache.TryGetValue(EmoteCacheKey, out cachedEmotes) && cachedEmotes != null)
            {
                logger.LogWarning("Emote refresh was incomplete; keeping the existing cache with {Count} emotes.", cachedEmotes.Count);
                return MergeChatTrackedEmotes(cachedEmotes);
            }

            if (!string.IsNullOrEmpty(channelId))
            {
                _cachedChannelId = channelId;
            }

            if (isIncomplete)
            {
                memoryCache.Set(EmoteCacheKey, emotes, EmptyEmoteCacheDuration);
            }
            else
            {
                memoryCache.Set(EmoteCacheKey, emotes);
            }

            logger.LogInformation("Fetched {Count} emotes (native + third-party) and cached result (ChannelId={ChannelId})", emotes.Count, channelId ?? "null");
            return emotes;
        }
        finally
        {
            _fetchLock.Release();
        }
    }

    private Dictionary<string, string> MergeChatTrackedEmotes(Dictionary<string, string> source)
    {
        if (_chatTrackedEmotes.IsEmpty) return source;

        var version = Volatile.Read(ref _chatTrackedVersion);
        lock (_mergeLock)
        {
            if (ReferenceEquals(_lastMergedSource, source) && _lastMergedVersion == version && _lastMergedResult != null)
            {
                return _lastMergedResult;
            }
        }

        var hasMissing = false;
        foreach (var (k, _) in _chatTrackedEmotes)
        {
            if (!source.ContainsKey(k))
            {
                hasMissing = true;
                break;
            }
        }

        Dictionary<string, string> result;
        if (!hasMissing)
        {
            result = source;
        }
        else
        {
            var copy = new Dictionary<string, string>(source, StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in _chatTrackedEmotes)
            {
                if (!copy.ContainsKey(k))
                {
                    copy[k] = v;
                }
            }
            result = copy;
        }

        lock (_mergeLock)
        {
            _lastMergedSource = source;
            _lastMergedVersion = version;
            _lastMergedResult = result;
        }
        return result;
    }

    public async Task<string?> ResolveEmoteUrlAsync(string emoteName)
    {
        if (string.IsNullOrWhiteSpace(emoteName)) return null;
        var cleanName = emoteName.Trim();

        // 1. Check chat-tracked emotes first (O(1), zero latency)
        if (_chatTrackedEmotes.TryGetValue(cleanName, out var chatUrl) && !string.IsNullOrWhiteSpace(chatUrl))
        {
            return chatUrl;
        }

        // 2. Check cached dictionary
        var emotes = await GetEmotesAsync();
        if (emotes.TryGetValue(cleanName, out var url) && !string.IsNullOrWhiteSpace(url))
        {
            return url;
        }

        // 3. If the first fetch happened before a channel ID was available, refresh on a miss
        // once the ID appears. The old cache remains readable during this fetch.
        try
        {
            var channelId = await twitchService.GetBroadcasterUserId();
            var hadMissingChannelId = string.IsNullOrEmpty(_cachedChannelId) && !string.IsNullOrEmpty(channelId);

            if (hadMissingChannelId)
            {
                emotes = await RefreshEmotesAsync();
                if (emotes.TryGetValue(cleanName, out url) && !string.IsNullOrWhiteSpace(url))
                {
                    return url;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to refresh emote cache while resolving '{EmoteName}'", cleanName);
        }

        return null;
    }

    private async Task<Dictionary<string, string>> FetchAllEmotesAsync(string? channelId)
    {
        var http = httpClientFactory.CreateClient("Emotes");

        var bttvGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var bttvChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var ffzGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var ffzChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sevenTvGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sevenTvChannel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var twitchNative = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var tasks = new List<Task>
        {
            FetchBttvGlobalAsync(http, bttvGlobal),
            FetchBttvChannelAsync(http, bttvChannel, channelId),
            FetchFfzGlobalAsync(http, ffzGlobal),
            FetchFfzChannelAsync(http, ffzChannel, channelId),
            FetchSevenTvGlobalAsync(http, sevenTvGlobal),
            FetchSevenTvChannelAsync(http, sevenTvChannel, channelId),
            FetchTwitchEmotesAsync(twitchNative)
        };

        await Task.WhenAll(tasks);

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dict in new[] { bttvGlobal, bttvChannel, ffzGlobal, ffzChannel, sevenTvGlobal, sevenTvChannel, twitchNative })
        {
            foreach (var kvp in dict)
            {
                result[kvp.Key] = kvp.Value;
            }
        }

        return result;
    }

    private async Task FetchTwitchEmotesAsync(Dictionary<string, string> result)
    {
        try
        {
            var twitchEmotes = await twitchService.GetChatEmotesAsync();
            foreach (var (name, url) in twitchEmotes)
            {
                result[name] = url;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch native Twitch emotes");
        }
    }

    private async Task FetchBttvGlobalAsync(HttpClient http, Dictionary<string, string> result)
    {
        try
        {
            var resp = await http.GetAsync("https://api.betterttv.net/3/cached/emotes/global");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            foreach (var emote in doc.RootElement.EnumerateArray())
            {
                if (emote.TryGetProperty("code", out var code) &&
                    emote.TryGetProperty("id", out var id))
                {
                    result[code.GetString()!] = $"https://cdn.betterttv.net/emote/{id.GetString()}/1x";
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch BTTV global emotes");
        }
    }

    private async Task FetchBttvChannelAsync(HttpClient http, Dictionary<string, string> result, string? channelId)
    {
        if (string.IsNullOrEmpty(channelId)) return;
        try
        {
            var resp = await http.GetAsync($"https://api.betterttv.net/3/cached/users/twitch/{channelId}");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            foreach (var prop in new[] { "channelEmotes", "sharedEmotes" })
            {
                if (doc.RootElement.TryGetProperty(prop, out var arr))
                {
                    foreach (var emote in arr.EnumerateArray())
                    {
                        if (emote.TryGetProperty("code", out var code) &&
                            emote.TryGetProperty("id", out var id))
                        {
                            result[code.GetString()!] = $"https://cdn.betterttv.net/emote/{id.GetString()}/1x";
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch BTTV channel emotes for {ChannelId}", channelId);
        }
    }

    private async Task FetchSevenTvGlobalAsync(HttpClient http, Dictionary<string, string> result)
    {
        try
        {
            var resp = await http.GetAsync("https://7tv.io/v3/emote-sets/global");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("emotes", out var emotes))
                ParseSevenTvEmotes(emotes, result);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch 7TV global emotes");
        }
    }

    private async Task FetchFfzGlobalAsync(HttpClient http, Dictionary<string, string> result)
    {
        try
        {
            var resp = await http.GetAsync("https://api.frankerfacez.com/v1/set/global");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (!doc.RootElement.TryGetProperty("sets", out var sets)) return;
            foreach (var set in sets.EnumerateObject())
            {
                if (set.Value.TryGetProperty("emoticons", out var emoticons))
                    ParseFfzEmoticons(emoticons, result);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch FFZ global emotes");
        }
    }

    private async Task FetchFfzChannelAsync(HttpClient http, Dictionary<string, string> result, string? channelId)
    {
        if (string.IsNullOrEmpty(channelId)) return;
        try
        {
            var resp = await http.GetAsync($"https://api.frankerfacez.com/v1/room/id/{channelId}");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (!doc.RootElement.TryGetProperty("sets", out var sets)) return;
            foreach (var set in sets.EnumerateObject())
            {
                if (set.Value.TryGetProperty("emoticons", out var emoticons))
                    ParseFfzEmoticons(emoticons, result);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch FFZ channel emotes for {ChannelId}", channelId);
        }
    }

    private static void ParseFfzEmoticons(JsonElement emoticons, Dictionary<string, string> result)
    {
        foreach (var emote in emoticons.EnumerateArray())
        {
            if (!emote.TryGetProperty("name", out var name)) continue;
            if (!emote.TryGetProperty("urls", out var urls)) continue;
            // urls keys are "1", "2", "4" — prefer 1x
            if (!urls.TryGetProperty("1", out var url1)) continue;
            var rawUrl = url1.GetString();
            if (string.IsNullOrEmpty(rawUrl)) continue;
            result[name.GetString()!] = rawUrl.StartsWith("//") ? $"https:{rawUrl}" : rawUrl;
        }
    }

    private async Task FetchSevenTvChannelAsync(HttpClient http, Dictionary<string, string> result, string? channelId)
    {
        if (string.IsNullOrEmpty(channelId)) return;
        try
        {
            var resp = await http.GetAsync($"https://7tv.io/v3/users/twitch/{channelId}");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("emote_set", out var set) &&
                set.TryGetProperty("emotes", out var emotes))
            {
                ParseSevenTvEmotes(emotes, result);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch 7TV channel emotes for {ChannelId}", channelId);
        }
    }

    private static void ParseSevenTvEmotes(JsonElement emotes, Dictionary<string, string> result)
    {
        foreach (var emote in emotes.EnumerateArray())
        {
            if (!emote.TryGetProperty("name", out var name)) continue;
            if (!emote.TryGetProperty("data", out var data)) continue;
            if (!data.TryGetProperty("host", out var host)) continue;
            if (!host.TryGetProperty("url", out var url)) continue;
            var hostUrl = url.GetString();
            if (string.IsNullOrEmpty(hostUrl)) continue;
            // host.url is protocol-relative (//cdn.7tv.app/emote/...)
            result[name.GetString()!] = $"https:{hostUrl}/1x.webp";
        }
    }
}
