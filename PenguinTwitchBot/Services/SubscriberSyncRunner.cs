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

    public string? LastError { get; private set; }

    public bool TryStart()
    {
        lock (_gate)
        {
            if (IsRunning) return false;

            LastError = null;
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
            LastError = "The subscriber sync was cancelled.";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Subscriber sync failed");
            LastError = $"Subscriber sync failed: {ex.Message}";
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
