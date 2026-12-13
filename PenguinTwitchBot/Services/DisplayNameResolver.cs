using System.Collections.Concurrent;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public interface IDisplayNameResolver
{
    Task<IReadOnlyDictionary<string, string>> ByUserIdsAsync(IEnumerable<string?> userIds, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, string>> ByUsernamesAsync(IEnumerable<string?> usernames, CancellationToken ct = default);
    Task<string> ForUserIdAsync(string? userId, string fallback, CancellationToken ct = default);
    Task<string> ForUsernameAsync(string? username, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, string>> LoginsByUserIdsAsync(IEnumerable<string?> userIds, CancellationToken ct = default);
}

public static class DisplayNameLookup
{
    public static async Task<List<Models.LeaderPosition>> WithDisplayNamesAsync(this IDisplayNameResolver? resolver, List<Models.LeaderPosition> positions)
    {
        if (resolver == null) return positions;
        var names = await resolver.ByUserIdsAsync(positions.Select(p => p.UserId));
        foreach (var position in positions) position.Name = names.Get(position.UserId, position.Name);
        return positions;
    }

    public static string Get(this IReadOnlyDictionary<string, string> names, string? key, string? fallback = null) =>
        !string.IsNullOrWhiteSpace(key) && names.TryGetValue(key, out var name) ? name : fallback ?? key ?? string.Empty;
}

public sealed class DisplayNameResolver(IServiceScopeFactory scopeFactory, TimeProvider? timeProvider = null) : IDisplayNameResolver
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MissTtl = TimeSpan.FromSeconds(30);
    private const int MaxCacheEntries = 20000;
    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, (string Name, DateTimeOffset At)> _byUserId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (string Name, DateTimeOffset At)> _byUsername = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyDictionary<string, string>> ByUserIdsAsync(IEnumerable<string?> userIds, CancellationToken ct = default) =>
        ResolveAsync(userIds, _byUserId, StringComparer.Ordinal, async (db, keys) =>
            (await db.Viewers.Find(v => keys.Contains(v.UserId)).Select(v => new { Key = v.UserId, v.DisplayName }).ToListAsync(ct))
                .Select(v => (v.Key, v.DisplayName)), ct);

    public async Task<IReadOnlyDictionary<string, string>> ByUsernamesAsync(IEnumerable<string?> usernames, CancellationToken ct = default)
    {
        var inputs = usernames.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!).ToList();
        var resolved = await ResolveAsync(inputs.Select(NormalizeUsername), _byUsername, StringComparer.OrdinalIgnoreCase, async (db, keys) =>
            (await db.Viewers.Find(v => keys.Contains(v.Username)).Select(v => new { Key = v.Username, v.DisplayName }).ToListAsync(ct))
                .Select(v => (v.Key, v.DisplayName)), ct);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in inputs)
        {
            if (resolved.TryGetValue(NormalizeUsername(input), out var name)) result[input] = name;
        }
        return result;
    }

    private static string NormalizeUsername(string username) => username.Trim().TrimStart('@').ToLowerInvariant();

    public async Task<string> ForUserIdAsync(string? userId, string fallback, CancellationToken ct = default) =>
        (await ByUserIdsAsync([userId], ct)).Get(userId, fallback);

    public async Task<string> ForUsernameAsync(string? username, CancellationToken ct = default) =>
        (await ByUsernamesAsync([username], ct)).Get(username);

    public async Task<IReadOnlyDictionary<string, string>> LoginsByUserIdsAsync(IEnumerable<string?> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!).Distinct(StringComparer.Ordinal).ToList();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ids.Count == 0) return result;
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        foreach (var chunk in ids.Chunk(500))
        {
            var keys = chunk.ToList();
            foreach (var viewer in await db.Viewers.Find(v => keys.Contains(v.UserId)).Select(v => new { v.UserId, v.Username }).ToListAsync(ct))
            {
                if (!string.IsNullOrWhiteSpace(viewer.Username)) result[viewer.UserId] = viewer.Username;
            }
        }
        return result;
    }

    private async Task<IReadOnlyDictionary<string, string>> ResolveAsync(
        IEnumerable<string?> keys,
        ConcurrentDictionary<string, (string Name, DateTimeOffset At)> cache,
        StringComparer comparer,
        Func<IUnitOfWork, List<string>, Task<IEnumerable<(string Key, string DisplayName)>>> load,
        CancellationToken ct)
    {
        var now = _clock.GetUtcNow();
        var result = new Dictionary<string, string>(comparer);
        var missing = new List<string>();
        foreach (var key in keys.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k!).Distinct(comparer))
        {
            if (cache.TryGetValue(key, out var hit) && now - hit.At < (hit.Name.Length > 0 ? Ttl : MissTtl))
            {
                if (hit.Name.Length > 0) result[key] = hit.Name;
            }
            else missing.Add(key);
        }
        if (missing.Count == 0) return result;

        if (cache.Count > MaxCacheEntries) cache.Clear();
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        foreach (var chunk in missing.Chunk(500))
        {
            foreach (var (key, displayName) in await load(db, chunk.ToList()))
            {
                if (string.IsNullOrWhiteSpace(displayName)) continue;
                result[key] = displayName;
            }
        }
        foreach (var key in missing)
        {
            cache[key] = (result.TryGetValue(key, out var name) ? name : string.Empty, now);
        }
        return result;
    }
}
