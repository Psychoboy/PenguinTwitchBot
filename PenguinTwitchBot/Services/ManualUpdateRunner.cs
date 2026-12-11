namespace PenguinTwitchBot.Services;

public sealed record ManualUpdateOutcome(bool Started, string Message, DateTime CompletedAtUtc);

public interface IManualUpdateRunner
{
    bool IsRunning { get; }
    UpdateProgressState? Progress { get; }
    ManualUpdateOutcome? LastOutcome { get; }
    bool TryStart();
}

public sealed class ManualUpdateRunner(IVersionCheckService versionCheckService, ILogger<ManualUpdateRunner> logger) : IManualUpdateRunner
{
    private readonly object _gate = new();
    private Task? _running;
    private UpdateProgressState? _progress;
    private ManualUpdateOutcome? _lastOutcome;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _running is { IsCompleted: false };
            }
        }
    }

    public UpdateProgressState? Progress
    {
        get
        {
            lock (_gate)
            {
                return _running is { IsCompleted: false } ? _progress : null;
            }
        }
    }

    public ManualUpdateOutcome? LastOutcome
    {
        get
        {
            lock (_gate)
            {
                return _lastOutcome;
            }
        }
    }

    public bool TryStart()
    {
        lock (_gate)
        {
            if (_running is { IsCompleted: false }) return false;

            _progress = new UpdateProgressState("Starting update...", 0);
            _running = Task.Run(RunAsync);
            return true;
        }
    }

    private async Task RunAsync()
    {
        var progress = new SynchronousProgress(state =>
        {
            lock (_gate)
            {
                _progress = state with { Percent = Math.Clamp(state.Percent, 0, 100) };
            }
        });

        ManualUpdateOutcome outcome;
        try
        {
            var result = await versionCheckService.StartManualUpdateAsync(CancellationToken.None, progress);
            outcome = new ManualUpdateOutcome(result.Started, result.Message, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Manual update failed");
            outcome = new ManualUpdateOutcome(false, $"Failed to start update: {ex.Message}", DateTime.UtcNow);
        }

        lock (_gate)
        {
            _lastOutcome = outcome;
            _progress = null;
        }
    }

    private sealed class SynchronousProgress(Action<UpdateProgressState> report) : IProgress<UpdateProgressState>
    {
        public void Report(UpdateProgressState value) => report(value);
    }
}
