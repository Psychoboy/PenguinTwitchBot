using PenguinTwitchBot.Bot.Core;

namespace PenguinTwitchBot.Services;

public interface ISubscriberSyncRunner
{
    bool IsRunning { get; }
    bool CanCancel { get; }
    string? LastError { get; }
    bool TryStart();
    bool Cancel();
}

public sealed class SubscriberSyncRunner(ISubscriptionTracker subscriptionTracker, ILogger<SubscriberSyncRunner> logger) : ISubscriberSyncRunner
{
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private Task? _running;

    public bool IsRunning => subscriptionTracker.IsSyncInProgress || _running is { IsCompleted: false };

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

    private string? _lastError;
    private DateTime _lastErrorUtc;

    public string? LastError
    {
        get
        {
            lock (_gate)
            {
                var lastSuccess = subscriptionTracker.LastSyncResult?.CompletedAtUtc ?? DateTime.MinValue;
                return _lastError is not null && _lastErrorUtc > lastSuccess ? _lastError : null;
            }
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

    public bool TryStart()
    {
        lock (_gate)
        {
            if (IsRunning) return false;

            _lastError = null;
            var cts = new CancellationTokenSource();
            _cts = cts;
            _running = Task.Run(() => RunAsync(cts));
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

    private async Task RunAsync(CancellationTokenSource cts)
    {
        try
        {
            await subscriptionTracker.SyncSubscribersFromTwitchAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            RecordError("The subscriber sync was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Subscriber sync failed");
            RecordError($"Subscriber sync failed: {ex.Message}");
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cts, cts)) _cts = null;
            }
            cts.Dispose();
        }
    }
}
