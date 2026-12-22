using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;

public sealed record PeopleFishSyncResult(int Active, int Created, int Disabled, int AvatarsUpdated, int AvatarsFailed);

public static class PeopleFishExclusions
{
    public const string OptedOut = "opted-out";
    public const string NotSeenRecently = "not-seen-recently";
    public const string Bot = "bot";
    public const string Banned = "banned";
    public const string RoleOff = "role-off";
}

public sealed record PeopleFishCandidate(Viewer Viewer, string? Role, string? Exclusion);

public sealed record PeopleFishPerson(PeopleFishCandidate Candidate, FishType? Fish);

public sealed record PeopleFishLinkSuggestion(Guid FishId, string FishName, string UserId, string DisplayName);

public interface IPeopleFishService
{
    Task<PeopleFishSettings> GetSettingsAsync();
    Task SaveSettingsAsync(PeopleFishSettings settings);
    Task<PeopleFishSyncResult> SyncAsync(bool refreshAvatars, CancellationToken cancellationToken = default);
    Task<List<PeopleFishCandidate>> GetCandidatesAsync();
    Task<List<PeopleFishPerson>> GetPeopleAsync();
    Task<List<PeopleFishLinkSuggestion>> GetLinkSuggestionsAsync();
    Task SetOptedOutAsync(string userId, bool optedOut);
    Task<bool> ResetAsync(Guid fishId, PersonFishOverrides fields);
    Task<bool> RefreshAvatarAsync(Guid fishId);
    Task<string?> LinkAsync(Guid fishId, string userId);
    Task<bool> UnlinkAsync(Guid fishId);
}

public sealed class PeopleFishService(
    IServiceScopeFactory scopeFactory,
    IPeopleFishStore store,
    ITwitchService twitchService,
    IKnownBots knownBots,
    IFishingService fishingService,
    IHttpClientFactory httpClientFactory,
    ILogger<PeopleFishService> logger,
    TimeProvider? timeProvider = null) : IPeopleFishService, IHostedService, IDisposable
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    public const string AvatarHost = "static-cdn.jtvnw.net";
    private const long MaxAvatarBytes = 5 * 1024 * 1024;
    private static readonly TimeSpan FirstSyncDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan SyncInterval = TimeSpan.FromHours(1);


    private readonly SemaphoreSlim _syncLock = new(1, 1);
    // Serializes settings and link edits, so read-modify-write changes can't overwrite each other.
    private readonly SemaphoreSlim _editLock = new(1, 1);
    private ITimer? _timer;
    private DateTimeOffset _lastAvatarRefresh = DateTimeOffset.MinValue;
    internal TimeSpan AvatarDownloadTimeout { get; set; } = TimeSpan.FromSeconds(30);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _timer = clock.CreateTimer(_ => _ = RunScheduledAsync(), null, FirstSyncDelay, SyncInterval);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _syncLock.Dispose();
        _editLock.Dispose();
    }

    public Task<PeopleFishSettings> GetSettingsAsync() => store.LoadAsync();

    // Opt-outs are only changed through SetOptedOutAsync, so a settings form opened earlier can't undo one.
    public async Task SaveSettingsAsync(PeopleFishSettings settings)
    {
        await EditAsync(async () =>
        {
            settings.OptedOut = (await store.LoadAsync()).OptedOut;
            await store.SaveAsync(settings);
        });
        await SyncAsync(refreshAvatars: false);
    }

    private async Task<T> EditAsync<T>(Func<Task<T>> edit)
    {
        await _editLock.WaitAsync();
        try
        {
            return await edit();
        }
        finally
        {
            _editLock.Release();
        }
    }

    private Task EditAsync(Func<Task> edit) => EditAsync(async () =>
    {
        await edit();
        return true;
    });

    private async Task RunScheduledAsync()
    {
        try
        {
            var settings = await store.LoadAsync();
            var avatarsDue = clock.GetUtcNow() - _lastAvatarRefresh >= TimeSpan.FromHours(settings.AvatarRefreshHours);
            await SyncAsync(avatarsDue);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "People fish sync failed.");
        }
    }

    public async Task<List<PeopleFishCandidate>> GetCandidatesAsync()
    {
        var settings = await store.LoadAsync();
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        return await LoadCandidatesAsync(db, settings);
    }

    public async Task<List<PeopleFishPerson>> GetPeopleAsync()
    {
        var settings = await store.LoadAsync();
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var candidates = await LoadCandidatesAsync(db, settings);
        var fish = await LoadPeopleFishAsync(db, CancellationToken.None);
        return candidates.Select(c => new PeopleFishPerson(c, fish.GetValueOrDefault(c.Viewer.UserId))).ToList();
    }

    public async Task<List<PeopleFishLinkSuggestion>> GetLinkSuggestionsAsync()
    {
        var settings = await store.LoadAsync();
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var candidates = await LoadCandidatesAsync(db, settings);
        var normalFish = await db.FishTypes.Find(f => f.PersonUserId == null && f.Enabled).ToListAsync();
        var suggestions = new List<PeopleFishLinkSuggestion>();
        foreach (var fish in normalFish)
        {
            var name = fish.Name.Trim();
            var match = candidates.FirstOrDefault(c =>
                c.Viewer.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                c.Viewer.Username.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match != null)
                suggestions.Add(new PeopleFishLinkSuggestion(fish.Id, fish.Name, match.Viewer.UserId, DisplayNameOf(match.Viewer)));
        }
        return suggestions;
    }

    public async Task SetOptedOutAsync(string userId, bool optedOut)
    {
        await EditAsync(async () =>
        {
            var settings = await store.LoadAsync();
            settings.OptedOut.RemoveAll(id => id == userId);
            if (optedOut) settings.OptedOut.Add(userId);
            await store.SaveAsync(settings);
        });
        await SyncAsync(refreshAvatars: false);
    }

    public async Task<bool> ResetAsync(Guid fishId, PersonFishOverrides fields)
    {
        var found = await UpdatePersonFishAsync(fishId, row =>
        {
            row.PersonOverrides &= ~fields;
            if (fields.HasFlag(PersonFishOverrides.Image)) row.PersonImageSource = null;
        });
        if (found) await SyncAsync(refreshAvatars: false);
        return found;
    }

    public async Task<bool> RefreshAvatarAsync(Guid fishId)
    {
        var found = await UpdatePersonFishAsync(fishId, row => row.PersonImageSource = null);
        if (found) await SyncAsync(refreshAvatars: false);
        return found;
    }

    public async Task<string?> LinkAsync(Guid fishId, string userId)
    {
        var error = await EditAsync(() => LinkCoreAsync(fishId, userId));
        if (error == null) await SyncAsync(refreshAvatars: false);
        return error;
    }

    private async Task<string?> LinkCoreAsync(Guid fishId, string userId)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var fish = await db.FishTypes.Find(f => f.Id == fishId).FirstOrDefaultAsync();
            if (fish == null) return "Fish type not found.";
            if (fish.PersonUserId != null) return "This fish is already a people fish.";
            if (!await db.Viewers.Find(v => v.UserId == userId).AnyAsync()) return "Viewer not found.";

            // The fish the sync made for them before the link stays as a normal, disabled fish so its catches keep their history.
            foreach (var previous in await db.FishTypes.Find(f => f.PersonUserId == userId).ToListAsync())
            {
                ClearPerson(previous);
                previous.Enabled = false;
            }
            fish.PersonUserId = userId;
            fish.PersonOverrides = PersonFishOverrides.Name | PersonFishOverrides.Image | PersonFishOverrides.Rarity
                | PersonFishOverrides.Gold | PersonFishOverrides.Weight | PersonFishOverrides.Category;
            await db.SaveChangesAsync();
        }
        return null;
    }

    public async Task<bool> UnlinkAsync(Guid fishId)
    {
        var found = await UpdatePersonFishAsync(fishId, ClearPerson);
        if (found) await SyncAsync(refreshAvatars: false);
        return found;
    }

    private static void ClearPerson(FishType row)
    {
        row.PersonUserId = null;
        row.PersonRole = null;
        row.PersonImageSource = null;
        row.PersonOverrides = PersonFishOverrides.None;
    }

    private Task<bool> UpdatePersonFishAsync(Guid fishId, Action<FishType> update) => EditAsync(async () =>
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var row = await db.FishTypes.Find(f => f.Id == fishId && f.PersonUserId != null).FirstOrDefaultAsync();
        if (row == null) return false;
        update(row);
        await db.SaveChangesAsync();
        return true;
    });

    private static async Task<Dictionary<string, FishType>> LoadPeopleFishAsync(IUnitOfWork db, CancellationToken cancellationToken)
    {
        var fish = await db.FishTypes.Find(f => f.PersonUserId != null).Include(f => f.Categories).ToListAsync(cancellationToken);
        return fish.GroupBy(f => f.PersonUserId!).ToDictionary(g => g.Key, g => g.First());
    }

    private static string DisplayNameOf(Viewer viewer) =>
        string.IsNullOrWhiteSpace(viewer.DisplayName) ? viewer.Username : viewer.DisplayName;

    public async Task<PeopleFishSyncResult> SyncAsync(bool refreshAvatars, CancellationToken cancellationToken = default)
    {
        await _syncLock.WaitAsync(cancellationToken);
        try
        {
            var settings = await store.LoadAsync();
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var candidates = settings.Enabled ? await LoadCandidatesAsync(db, settings) : [];
            var active = candidates.Where(c => c.Role != null && c.Exclusion == null).ToDictionary(c => c.Viewer.UserId);
            var byUser = await LoadPeopleFishAsync(db, cancellationToken);

            int created = 0, disabled = 0;
            foreach (var (userId, candidate) in active)
            {
                if (!byUser.TryGetValue(userId, out var row))
                {
                    row = new FishType { Id = Guid.NewGuid(), PersonUserId = userId };
                    await db.FishTypes.AddAsync(row);
                    byUser[userId] = row;
                    created++;
                }
                Apply(row, candidate.Viewer, candidate.Role!, settings.RoleSettings(candidate.Role!));
            }
            foreach (var row in byUser.Values.Where(row => !active.ContainsKey(row.PersonUserId!) && row.Enabled))
            {
                row.Enabled = false;
                disabled++;
            }

            var (avatarsUpdated, avatarsFailed) = await UpdateAvatarsAsync(
                scope, byUser.Values.Where(row => row.Enabled && !row.PersonOverrides.HasFlag(PersonFishOverrides.Image)).ToList(),
                refreshAvatars, cancellationToken);
            if (refreshAvatars) _lastAvatarRefresh = clock.GetUtcNow();

            await db.SaveChangesAsync();
            fishingService.InvalidateCache();
            return new PeopleFishSyncResult(active.Count, created, disabled, avatarsUpdated, avatarsFailed);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task<List<PeopleFishCandidate>> LoadCandidatesAsync(IUnitOfWork db, PeopleFishSettings settings)
    {
        var viewers = await db.Viewers.Find(v => (v.isMod || v.isVip || v.isSub) && !v.isBroadcaster).ToListAsync();
        var banned = (await db.BannedViewers.Query().Select(b => b.UserId).ToListAsync()).ToHashSet();
        var optedOut = settings.OptedOut.ToHashSet();
        var now = clock.GetUtcNow().UtcDateTime;

        var result = new List<PeopleFishCandidate>(viewers.Count);
        foreach (var viewer in viewers.Where(v => !string.IsNullOrWhiteSpace(v.UserId)))
        {
            var roles = settings.RolePriority.Where(role => HasRole(viewer, role)).ToList();
            var enabledRoles = roles.Where(role => settings.RoleSettings(role).Enabled).ToList();
            // The highest role whose "seen within" window they meet; lower roles are a fallback.
            var role = enabledRoles.FirstOrDefault(r => SeenWithin(viewer, settings.RoleSettings(r).SeenWithinDays, now));
            string? exclusion =
                optedOut.Contains(viewer.UserId) ? PeopleFishExclusions.OptedOut
                : banned.Contains(viewer.UserId) ? PeopleFishExclusions.Banned
                : knownBots.IsStreamerOrBot(viewer.Username) ? PeopleFishExclusions.Bot
                : enabledRoles.Count == 0 ? PeopleFishExclusions.RoleOff
                : role == null ? PeopleFishExclusions.NotSeenRecently
                : null;
            result.Add(new PeopleFishCandidate(viewer, role ?? enabledRoles.FirstOrDefault() ?? roles.FirstOrDefault(), exclusion));
        }
        return result;
    }

    private static bool HasRole(Viewer viewer, string role) => role switch
    {
        PeopleFishRoles.Moderator => viewer.isMod,
        PeopleFishRoles.Vip => viewer.isVip,
        PeopleFishRoles.Subscriber => viewer.isSub,
        _ => false,
    };

    private static bool SeenWithin(Viewer viewer, int days, DateTime now) =>
        days <= 0 || viewer.LastSeen >= now.AddDays(-days);

    internal static void Apply(FishType row, Viewer viewer, string role, PeopleFishRoleSettings roleSettings)
    {
        var overrides = row.PersonOverrides;
        row.PersonRole = role;
        row.Enabled = true;
        if (!overrides.HasFlag(PersonFishOverrides.Name))
            row.Name = DisplayNameOf(viewer);
        if (!overrides.HasFlag(PersonFishOverrides.Rarity)) row.Rarity = roleSettings.Rarity;
        if (!overrides.HasFlag(PersonFishOverrides.Gold)) row.BaseGold = roleSettings.BaseGold;
        if (!overrides.HasFlag(PersonFishOverrides.Weight)) row.BaseWeight = roleSettings.BaseWeight;
        if (!overrides.HasFlag(PersonFishOverrides.Category))
        {
            var current = row.Categories.Select(c => c.Category).ToList();
            if (current.Count != 1 || current[0] != roleSettings.Category)
            {
                row.Categories.Clear();
                row.Categories.Add(new FishCategory { Category = roleSettings.Category });
            }
        }
    }

    private async Task<(int Updated, int Failed)> UpdateAvatarsAsync(AsyncServiceScope scope, List<FishType> rows, bool refreshAll, CancellationToken cancellationToken)
    {
        var due = rows.Where(row => refreshAll || string.IsNullOrEmpty(row.ImageFileName) || string.IsNullOrEmpty(row.PersonImageSource)).ToList();
        if (due.Count == 0) return (0, 0);

        var users = await twitchService.GetUsersByIdsAsync(due.Select(row => row.PersonUserId!));
        var images = scope.ServiceProvider.GetRequiredService<IFishImageFiles>();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var imageOwners = (await db.FishTypes.Query().Where(f => f.ImageFileName != "").Select(f => new { f.Id, f.ImageFileName }).ToListAsync(cancellationToken))
            .ToLookup(f => FishImageHelper.GetBaseName(f.ImageFileName), f => f.Id, StringComparer.OrdinalIgnoreCase);
        int updated = 0, failed = 0;
        foreach (var row in due)
        {
            if (!users.TryGetValue(row.PersonUserId!, out var user) || string.IsNullOrWhiteSpace(user.ProfileImageUrl)) continue;
            var url = user.ProfileImageUrl.Trim();
            if (url == row.PersonImageSource && !string.IsNullOrEmpty(row.ImageFileName)) continue;
            if (!IsTwitchAvatarUrl(url))
            {
                logger.LogWarning("Skipped a people fish avatar that isn't on the Twitch image host.");
                failed++;
                continue;
            }
            // Another fish can already use this file name (e.g. a fish named "person_1"); don't overwrite its picture.
            var key = $"person_{SafeKey(row.PersonUserId!)}";
            if (imageOwners[key].Any(id => id != row.Id)) key = $"{key}_{row.Id:N}";
            try
            {
                await using var image = await DownloadAsync(url, cancellationToken);
                row.ImageFileName = await images.SaveAsync(image, key);
                row.PersonImageSource = url;
                updated++;
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "The avatar download for people fish {UserId} took too long.", LogSanitizer.Clean(row.PersonUserId));
                failed++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not update the avatar for people fish {UserId}.", LogSanitizer.Clean(row.PersonUserId));
                failed++;
            }
        }
        return (updated, failed);
    }

    private async Task<Stream> DownloadAsync(string url, CancellationToken callerToken)
    {
        // HttpClient's timeout stops at the headers, so the body reads need their own deadline.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(callerToken);
        deadline.CancelAfter(AvatarDownloadTimeout);
        var cancellationToken = deadline.Token;
        using var http = httpClientFactory.CreateClient(nameof(PeopleFishService));
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaxAvatarBytes) throw new InvalidOperationException("The avatar is too large.");
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxAvatarBytes) throw new InvalidOperationException("The avatar is too large.");
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;
        return buffer;
    }

    internal static bool IsTwitchAvatarUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Equals(AvatarHost, StringComparison.OrdinalIgnoreCase);

    private static string SafeKey(string userId) =>
        new(userId.Where(char.IsAsciiLetterOrDigit).ToArray());
}
