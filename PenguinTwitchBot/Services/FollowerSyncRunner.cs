using PenguinTwitchBot.Bot.Core;

namespace PenguinTwitchBot.Services;

public interface IFollowerSyncRunner
{
    bool IsRunning { get; }
    bool CanCancel { get; }
    bool? RunningRemovesUnfollowed { get; }
    FollowerSyncProgress? Progress { get; }
    string? LastError { get; }
    bool TryStart(bool removeUnfollowed);
    bool Cancel();
}

public sealed class FollowerSyncRunner(IFollowTracker followTracker, ILogger<FollowerSyncRunner> logger) : IFollowerSyncRunner
{
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private Task? _running;
    private bool _removeUnfollowed;
    private FollowerSyncProgress? _progress;
    private string? _lastError;
    private DateTime _lastErrorUtc;

    public bool IsRunning => followTracker.IsSyncInProgress || IsRunnerActive;

    private bool IsRunnerActive
    {
        get
        {
            lock (_gate)
            {
                return _running is { IsCompleted: false };
            }
        }
    }

    public bool CanCancel
    {
        get
        {
            lock (_gate)
            {
                return _cts is { IsCancellationRequested: false } && _running is { IsCompleted: false };
            }
        }
    }

    public bool? RunningRemovesUnfollowed
    {
        get
        {
            lock (_gate)
            {
                return _running is { IsCompleted: false } ? _removeUnfollowed : null;
            }
        }
    }

    public FollowerSyncProgress? Progress
    {
        get
        {
            lock (_gate)
            {
                return _running is { IsCompleted: false } ? _progress : null;
            }
        }
    }

    public string? LastError
    {
        get
        {
            lock (_gate)
            {
                var lastSuccess = followTracker.LastSyncResult?.CompletedAtUtc ?? DateTime.MinValue;
                return _lastError is not null && _lastErrorUtc > lastSuccess ? _lastError : null;
            }
        }
    }

    public bool TryStart(bool removeUnfollowed)
    {
        lock (_gate)
        {
            if (followTracker.IsSyncInProgress || _running is { IsCompleted: false }) return false;

            _lastError = null;
            _progress = null;
            _removeUnfollowed = removeUnfollowed;
            var cts = new CancellationTokenSource();
            _cts = cts;
            _running = Task.Run(() => RunAsync(removeUnfollowed, cts));
            return true;
        }
    }

    public bool Cancel()
    {
        lock (_gate)
        {
            if (_cts is null || _cts.IsCancellationRequested || _running is not { IsCompleted: false }) return false;
            _cts.Cancel();
            return true;
        }
    }

    private async Task RunAsync(bool removeUnfollowed, CancellationTokenSource cts)
    {
        var progress = new SynchronousProgress(p =>
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cts, cts)) _progress = p;
            }
        });

        try
        {
            await followTracker.SyncFollowersAsync(removeUnfollowed, progress, cts.Token);
        }
        catch (OperationCanceledException)
        {
            RecordError("The follower sync was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Follower sync failed");
            RecordError($"Follower sync failed: {ex.Message}");
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cts, cts))
                {
                    _cts = null;
                    _progress = null;
                }
            }
            cts.Dispose();
        }
    }

    private void RecordError(string message)
    {
        lock (_gate)
        {
            _lastError = message;
            _lastErrorUtc = DateTime.UtcNow;
        }
    }

    private sealed class SynchronousProgress(Action<FollowerSyncProgress> report) : IProgress<FollowerSyncProgress>
    {
        public void Report(FollowerSyncProgress value) => report(value);
    }
}
