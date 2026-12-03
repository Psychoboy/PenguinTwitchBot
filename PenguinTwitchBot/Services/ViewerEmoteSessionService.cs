using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Caching.Memory;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.TwitchApi.Auth;

namespace PenguinTwitchBot.Services;

public interface IViewerEmoteSessionService
{
    event Action<string>? ViewerEmotesUpdated;

    bool HasViewerEmotesCached(string? userId);
    bool HasViewerSession(string? userId);
    bool IsLegacyCookieUser(string? userId);
    void MarkLegacyCookieUser(string? userId);
    void ClearViewerSession(string? userId);
    void SeedViewerSessionFromCookie(string userId, string accessToken, string? refreshToken, DateTime? expiresAtUtc);
    Task RefreshViewerEmotesAsync(string userId, string userAccessToken, string? refreshToken = null, int expiresInSeconds = 14400);
    Task<ViewerEmoteRefreshResult> RefreshViewerEmotesFromStoredTokenAsync(string userId, bool bypassRateLimit = false);
    bool TryGetCachedViewerEmotes(string userId, out Dictionary<string, string>? emotes, out bool shouldTriggerBackgroundRefresh);
}

public sealed class ViewerEmoteSessionService(
    IMemoryCache memoryCache,
    ITwitchService twitchService,
    ILogger<ViewerEmoteSessionService> logger,
    IAuthClient? authClient = null,
    IConfiguration? configuration = null) : IViewerEmoteSessionService
{
    private const string ViewerEmoteCachePrefix = "viewer_twitch_emotes_v1:";
    private static readonly TimeSpan ViewerEmoteCacheDuration = TimeSpan.FromHours(24);
    private static readonly TimeSpan PeriodicViewerEmoteRefreshInterval = TimeSpan.FromHours(2);
    private static readonly TimeSpan ManualViewerEmoteRefreshCooldown = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BackgroundRefreshRetryGap = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, ViewerOAuthSession> _viewerSessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _legacyCookieUsers = new(StringComparer.OrdinalIgnoreCase);
    private readonly KeyedSemaphore _viewerRefreshLocks = new(StringComparer.OrdinalIgnoreCase);

    private sealed class ViewerOAuthSession
    {
        public string AccessToken { get; set; } = string.Empty;
        public string? RefreshToken { get; set; }
        public DateTime TokenExpiresAtUtc { get; set; }
        public long LastEmoteRefreshTicks;
        public long LastBackgroundScheduleTicks;
    }

    public event Action<string>? ViewerEmotesUpdated;

    public bool HasViewerEmotesCached(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) &&
        memoryCache.TryGetValue($"{ViewerEmoteCachePrefix}{userId.Trim()}", out Dictionary<string, string>? cached) &&
        cached != null &&
        cached.Count > 0;

    public bool HasViewerSession(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) && _viewerSessions.ContainsKey(userId.Trim());

    public bool IsLegacyCookieUser(string? userId) =>
        !string.IsNullOrWhiteSpace(userId) && _legacyCookieUsers.ContainsKey(userId.Trim());

    public void MarkLegacyCookieUser(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        if (_legacyCookieUsers.Count > 1000)
        {
            _legacyCookieUsers.Clear();
        }

        _legacyCookieUsers[userId.Trim()] = 0;
    }

    public void ClearViewerSession(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        var key = userId.Trim();
        _viewerSessions.TryRemove(key, out _);
        _legacyCookieUsers.TryRemove(key, out _);
        memoryCache.Remove($"{ViewerEmoteCachePrefix}{key}");
    }

    public void SeedViewerSessionFromCookie(string userId, string accessToken, string? refreshToken, DateTime? expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(accessToken))
        {
            return;
        }

        var key = userId.Trim();
        _legacyCookieUsers.TryRemove(key, out _);
        var added = _viewerSessions.TryAdd(key, new ViewerOAuthSession
        {
            AccessToken = accessToken,
            RefreshToken = string.IsNullOrWhiteSpace(refreshToken) ? null : refreshToken,
            TokenExpiresAtUtc = expiresAtUtc ?? DateTime.UtcNow.AddMinutes(-1),
            LastEmoteRefreshTicks = DateTime.MinValue.Ticks,
            LastBackgroundScheduleTicks = DateTime.MinValue.Ticks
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
        _legacyCookieUsers.TryRemove(key, out _);
        using (await _viewerRefreshLocks.AcquireAsync(key, CancellationToken.None))
        {
            var session = _viewerSessions.GetOrAdd(key, _ => new ViewerOAuthSession());
            session.AccessToken = userAccessToken;
            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                session.RefreshToken = refreshToken;
            }
            session.TokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresInSeconds - 60));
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

        var notifyUpdated = false;
        ViewerEmoteRefreshResult result;

        using (await _viewerRefreshLocks.AcquireAsync(key, CancellationToken.None))
        {
            try
            {
                var lastRefreshUtc = new DateTime(Interlocked.Read(ref session.LastEmoteRefreshTicks), DateTimeKind.Utc);
                if (!bypassRateLimit && (DateTime.UtcNow - lastRefreshUtc) < ManualViewerEmoteRefreshCooldown)
                {
                    var waitSec = Math.Max(1, (int)Math.Ceiling((ManualViewerEmoteRefreshCooldown - (DateTime.UtcNow - lastRefreshUtc)).TotalSeconds));
                    return new ViewerEmoteRefreshResult(false, false, true, 0, $"Emotes were just refreshed. Try again in {waitSec}s.");
                }

                // Refresh OAuth access token proactively if expired
                if (DateTime.UtcNow >= session.TokenExpiresAtUtc)
                {
                    var (refreshedOk, permanentFailure) = await TryRefreshAccessTokenAsync(key, session);
                    if (permanentFailure || !refreshedOk)
                    {
                        _viewerSessions.TryRemove(key, out _);
                        return new ViewerEmoteRefreshResult(false, true, false, 0, "Your Twitch emote session expired. Please log out and back in to re-sync your personal emotes.");
                    }
                }

                Interlocked.Exchange(ref session.LastEmoteRefreshTicks, DateTime.UtcNow.Ticks);
                Dictionary<string, string> userEmotes;

                try
                {
                    userEmotes = await twitchService.GetUserAuthorizedEmotesAsync(session.AccessToken, key);
                }
                catch (HttpRequestException authEx) when (authEx.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    // Token was revoked, missing scope, or expired early: attempt one refresh-and-retry
                    var (refreshedOk, _) = await TryRefreshAccessTokenAsync(key, session);
                    if (!refreshedOk)
                    {
                        _viewerSessions.TryRemove(key, out _);
                        return new ViewerEmoteRefreshResult(false, true, false, 0, "Your Twitch emote session expired or lacks permission. Please log out and back in to re-sync your personal emotes.");
                    }

                    try
                    {
                        userEmotes = await twitchService.GetUserAuthorizedEmotesAsync(session.AccessToken, key);
                    }
                    catch (HttpRequestException retryAuthEx) when (retryAuthEx.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    {
                        logger.LogWarning(retryAuthEx, "Viewer OAuth token still unauthorized after refresh for {UserId}; re-login required", key);
                        _viewerSessions.TryRemove(key, out _);
                        return new ViewerEmoteRefreshResult(false, true, false, 0, "Your Twitch emote session expired or lacks permission. Please log out and back in to re-sync your personal emotes.");
                    }
                }

                var cacheKey = $"{ViewerEmoteCachePrefix}{key}";
                if (userEmotes.Count > 0)
                {
                    memoryCache.Set(cacheKey, userEmotes, new MemoryCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = ViewerEmoteCacheDuration,
                        Size = Math.Max(1, userEmotes.Count)
                    });
                    logger.LogInformation("Cached {Count} authorized Twitch emotes for viewer {UserId}", userEmotes.Count, key);
                    notifyUpdated = true;
                    result = new ViewerEmoteRefreshResult(true, false, false, userEmotes.Count, $"Refreshed {userEmotes.Count} Twitch emotes!");
                }
                else
                {
                    memoryCache.Remove(cacheKey);
                    result = new ViewerEmoteRefreshResult(false, false, false, 0, "Could not load personal Twitch emotes right now. Showing global and follower emotes.");
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not refresh authorized Twitch emotes for viewer {UserId}; falling back to public/follower emotes", key);
                result = new ViewerEmoteRefreshResult(false, false, false, 0, "Could not refresh Twitch emotes right now. Showing global and follower emotes.");
            }
        }

        if (notifyUpdated)
        {
            try
            {
                ViewerEmotesUpdated?.Invoke(key);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "A ViewerEmotesUpdated subscriber threw while notifying for viewer {UserId}", key);
            }
        }

        return result;
    }

    public bool TryGetCachedViewerEmotes(string userId, out Dictionary<string, string>? emotes, out bool shouldTriggerBackgroundRefresh)
    {
        shouldTriggerBackgroundRefresh = false;
        emotes = null;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        var key = userId.Trim();
        var cacheKey = $"{ViewerEmoteCachePrefix}{key}";
        var hasCached = memoryCache.TryGetValue(cacheKey, out Dictionary<string, string>? cached)
            && cached != null
            && cached.Count > 0;

        if (_viewerSessions.TryGetValue(key, out var session))
        {
            var nowTicks = DateTime.UtcNow.Ticks;
            var lastRefreshTicks = Interlocked.Read(ref session.LastEmoteRefreshTicks);
            var needsRefresh = !hasCached || (nowTicks - lastRefreshTicks) >= PeriodicViewerEmoteRefreshInterval.Ticks;
            if (needsRefresh)
            {
                var lastScheduled = Interlocked.Read(ref session.LastBackgroundScheduleTicks);
                if ((nowTicks - lastScheduled) >= BackgroundRefreshRetryGap.Ticks &&
                    Interlocked.CompareExchange(ref session.LastBackgroundScheduleTicks, nowTicks, lastScheduled) == lastScheduled)
                {
                    shouldTriggerBackgroundRefresh = true;
                }
            }
        }

        emotes = cached;
        return hasCached;
    }

    private async Task<(bool Refreshed, bool PermanentFailure)> TryRefreshAccessTokenAsync(string key, ViewerOAuthSession session)
    {
        if (string.IsNullOrWhiteSpace(session.RefreshToken) || authClient == null || configuration == null)
        {
            return (false, true);
        }

        var clientId = configuration["twitchClientId"];
        var clientSecret = configuration["twitchClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            return (false, true);
        }

        try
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
                return (true, false);
            }

            return (false, false);
        }
        catch (HttpRequestException httpEx) when (httpEx.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            logger.LogWarning(httpEx, "Viewer OAuth refresh token rejected for {UserId}; re-login required", key);
            return (false, true);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Transient error refreshing OAuth token for viewer {UserId}", key);
            return (false, false);
        }
    }
}
