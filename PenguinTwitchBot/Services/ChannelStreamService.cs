using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public interface IChannelStreamService
{
    /// <summary>The stream that is live, or the last one that was. Null until the first stream.</summary>
    Task<ChannelStream?> GetCurrentAsync();

    /// <summary>Newest first.</summary>
    Task<List<ChannelStream>> GetRecentAsync(int count);

    Task<double> GetNewStreamGapHoursAsync();
    Task SetNewStreamGapHoursAsync(double hours);
}

/// <summary>Counts streams. Going live again within the gap continues the same stream, so a crash doesn't start a new one.</summary>
public sealed class ChannelStreamService(
    IServiceBackbone serviceBackbone,
    IServiceScopeFactory scopeFactory,
    IGameSettingsService settings,
    ILogger<ChannelStreamService> logger,
    TimeProvider? timeProvider = null) : IChannelStreamService, IHostedService, IDisposable
{
    public const double DefaultGapHours = 4;
    public const double MaxGapHours = 24;
    private const string SettingsName = "ChannelStream";
    private const string GapSetting = "NewStreamGapHours";
    private static readonly TimeSpan Heartbeat = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private ITimer? _timer;
    private ChannelStream? _current;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        serviceBackbone.StreamStarted += OnStreamStartedAsync;
        serviceBackbone.StreamEnded += OnStreamEndedAsync;
        // The bot can start while the stream is already live, which raises no event.
        _timer = _clock.CreateTimer(_ => { if (serviceBackbone.IsOnline) _ = MarkOnlineAsync(); }, null, Heartbeat, Heartbeat);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        serviceBackbone.StreamStarted -= OnStreamStartedAsync;
        serviceBackbone.StreamEnded -= OnStreamEndedAsync;
        _timer?.Dispose();
        _timer = null;
        return Task.CompletedTask;
    }

    public async Task<ChannelStream?> GetCurrentAsync()
    {
        if (_current != null) return _current;
        return _current = (await GetRecentAsync(1)).FirstOrDefault();
    }

    public async Task<List<ChannelStream>> GetRecentAsync(int count)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        return await db.ChannelStreams.Query().AsNoTracking().OrderByDescending(x => x.StartedAtUtc).Take(count).ToListAsync();
    }

    public async Task<double> GetNewStreamGapHoursAsync() =>
        Math.Clamp(await settings.GetDoubleSetting(SettingsName, GapSetting, DefaultGapHours), 0, MaxGapHours);

    public Task SetNewStreamGapHoursAsync(double hours) =>
        settings.SetDoubleSetting(SettingsName, GapSetting, Math.Clamp(hours, 0, MaxGapHours));

    private Task OnStreamStartedAsync(object? sender, EventArgs e) => MarkOnlineAsync();

    private Task OnStreamEndedAsync(object? sender, EventArgs e) => MarkOnlineAsync(ending: true);

    internal async Task MarkOnlineAsync(bool ending = false)
    {
        await _lock.WaitAsync();
        try
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var gap = TimeSpan.FromHours(await GetNewStreamGapHoursAsync());
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var latest = await db.ChannelStreams.Query().OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync();
            // Missed heartbeats while the bot was down don't end a stream sooner than the gap.
            if (latest != null && now - latest.LastOnlineAtUtc <= Max(gap, Heartbeat * 3))
            {
                latest.LastOnlineAtUtc = now;
                db.ChannelStreams.Update(latest);
            }
            else if (!ending)
            {
                latest = new ChannelStream { Id = Guid.CreateVersion7(), StartedAtUtc = now, LastOnlineAtUtc = now };
                await db.ChannelStreams.AddAsync(latest);
                logger.LogInformation("Counting a new stream from {StartedAt}", now);
            }
            await db.SaveChangesAsync();
            _current = latest;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not update the current stream");
        }
        finally { _lock.Release(); }
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    public void Dispose()
    {
        _timer?.Dispose();
        _lock.Dispose();
    }
}
