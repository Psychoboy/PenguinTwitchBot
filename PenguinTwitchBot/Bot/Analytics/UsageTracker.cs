using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Analytics;

namespace PenguinTwitchBot.Bot.Analytics;

public interface IUsageTracker
{
    void Record(string category, string? item, string? viewer = null, long count = 1);
    Task FlushAsync(CancellationToken cancellationToken = default);
    DateTime Today();
    DateTime LocalDayStartUtc(DateTime day);
}

public readonly record struct UsageKey(DateTime Day, string Category, string Item, string Viewer);

public sealed class UsageTracker(
    IServiceScopeFactory scopeFactory,
    IUsageAnalyticsSettingsService settingsService,
    ILogger<UsageTracker> logger,
    TimeProvider? timeProvider = null) : BackgroundService, IUsageTracker
{
    public const int MaxItemLength = 128;
    public const int MaxViewerLength = 64;
    public const int MaxBufferedKeys = 50_000;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(6);

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _flushLock = new(1, 1);
    private readonly Lock _bufferLock = new();
    private ConcurrentDictionary<UsageKey, long> _buffer = new();
    private DateTimeOffset _lastCleanup = DateTimeOffset.MinValue;
    private int _droppedWarningLogged;

    public void Record(string category, string? item, string? viewer = null, long count = 1)
    {
        if (count <= 0 || string.IsNullOrWhiteSpace(item)) return;
        if (!UsageCategories.AreaByCategory.TryGetValue(category, out var area)) return;
        if (!settingsService.Current.IsEnabled(area)) return;

        var key = new UsageKey(Today(), category, Truncate(item.Trim(), MaxItemLength), Truncate(viewer?.Trim().ToLowerInvariant() ?? string.Empty, MaxViewerLength));
        lock (_bufferLock)
        {
            if (!_buffer.ContainsKey(key) && _buffer.Count >= MaxBufferedKeys)
            {
                if (Interlocked.Exchange(ref _droppedWarningLogged, 1) == 0)
                {
                    logger.LogWarning("Usage analytics buffer is full; new usage is dropped until the next write");
                }
                return;
            }
            _buffer.AddOrUpdate(key, count, (_, existing) => existing + count);
        }
    }

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        await _flushLock.WaitAsync(cancellationToken);
        try
        {
            ConcurrentDictionary<UsageKey, long> pending;
            lock (_bufferLock)
            {
                pending = _buffer;
                _buffer = new ConcurrentDictionary<UsageKey, long>();
            }
            Interlocked.Exchange(ref _droppedWarningLogged, 0);
            if (!pending.IsEmpty)
            {
                try
                {
                    await WriteAsync(pending, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Failed to write usage analytics; keeping counts for the next attempt");
                    lock (_bufferLock)
                    {
                        foreach (var (key, count) in pending)
                        {
                            _buffer.AddOrUpdate(key, count, (_, existing) => existing + count);
                        }
                    }
                }
            }

            if (_time.GetUtcNow() - _lastCleanup >= CleanupInterval)
            {
                _lastCleanup = _time.GetUtcNow();
                await CleanupAsync(cancellationToken);
            }
        }
        finally
        {
            _flushLock.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await settingsService.LoadAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load usage analytics settings; using defaults");
        }

        using var timer = new PeriodicTimer(FlushInterval, _time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await FlushAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        try
        {
            await FlushAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write usage analytics during shutdown");
        }
    }

    private async Task WriteAsync(ConcurrentDictionary<UsageKey, long> pending, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        foreach (var group in pending.GroupBy(p => (p.Key.Day, p.Key.Category)))
        {
            var items = group.Select(g => g.Key.Item).Distinct().ToList();
            var existing = await db.UsageDailyCounts
                .Where(r => r.Day == group.Key.Day && r.Category == group.Key.Category && items.Contains(r.Item))
                .ToListAsync(cancellationToken);
            var byKey = existing.ToDictionary(r => (r.Item, r.Viewer));

            foreach (var (key, count) in group)
            {
                if (byKey.TryGetValue((key.Item, key.Viewer), out var row))
                {
                    row.Count += count;
                }
                else
                {
                    var added = new UsageDailyCount { Day = key.Day, Category = key.Category, Item = key.Item, Viewer = key.Viewer, Count = count };
                    db.UsageDailyCounts.Add(added);
                    byKey[(key.Item, key.Viewer)] = added;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cutoff = Today().AddDays(-settingsService.Current.RetentionDays);
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var removed = await db.UsageDailyCounts.Where(r => r.Day < cutoff).ExecuteDeleteAsync(cancellationToken);
            if (removed > 0)
            {
                logger.LogInformation("Removed {Count} usage analytics rows older than {Cutoff:yyyy-MM-dd}", removed, cutoff);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to remove old usage analytics");
        }
    }

    public DateTime Today() => DateTime.SpecifyKind(_time.GetLocalNow().Date, DateTimeKind.Utc);

    public DateTime LocalDayStartUtc(DateTime day)
    {
        var zone = _time.LocalTimeZone;
        var start = DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(start))
        {
            start = start.AddMinutes(30);
        }
        return TimeZoneInfo.ConvertTimeToUtc(start, zone);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
