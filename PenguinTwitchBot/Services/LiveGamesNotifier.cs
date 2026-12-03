namespace PenguinTwitchBot.Services;

/// <summary>
/// Lightweight in-process push notifier for Live Games UI components (/play and homepage widget).
/// Fires whenever a drop game session, raffle, or viewer game action changes live game state.
/// </summary>
public interface ILiveGamesNotifier
{
    event Action? StateChanged;
    void NotifyStateChanged();
}

public sealed class LiveGamesNotifier(ILogger<LiveGamesNotifier> logger) : ILiveGamesNotifier
{
    public event Action? StateChanged;

    public void NotifyStateChanged()
    {
        var handlers = StateChanged;
        if (handlers == null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action)handler).Invoke();
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "LiveGamesNotifier subscriber threw during StateChanged notification.");
            }
        }
    }
}
