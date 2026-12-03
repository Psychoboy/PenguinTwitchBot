using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Games.Common
{
    public sealed record GamePacingStatus(
        StreamChatPacingMode Mode,
        int GlobalGapSeconds,
        bool QuietModeBlocksAutoGames,
        DateTime? LastGameEndedUtc,
        string? LastGameName,
        int RemainingGapSeconds);

    public interface IGamePacingService
    {
        event Action? StateChanged;

        Task<GamePacingStatus> GetStatusAsync();
        Task<(bool Allowed, string Reason)> CanStartTimedGameAsync(string gameName, string? triggeredBy, bool isManualDashboardOverride = false);
        void NotifyGameEnded(string gameName);
        void ResetCooldown();
    }

    /// <summary>
    /// Shared helper for sub-action handlers that gate timed games and raffles through <see cref="IGamePacingService"/>.
    /// </summary>
    public static class GamePacingGate
    {
        public static async Task<SubActionResult?> TryGateSubActionAsync(
            IGamePacingService? pacingService,
            string gameName,
            string? triggeredBy,
            ActionExecutionContext? context,
            int subActionIndex)
        {
            if (pacingService == null)
            {
                return null;
            }

            var (allowed, reason) = await pacingService.CanStartTimedGameAsync(gameName, triggeredBy);
            if (!allowed)
            {
                context?.LogMessage(subActionIndex, $"Skipped {gameName} session: {reason}");
                return SubActionResult.Break(reason);
            }

            return null;
        }
    }

    /// <summary>
    /// Coordinates global pacing between timed overlay minigames and raffles.
    /// Pacing gates new automated/action-triggered start requests; sessions already explicitly queued
    /// (for example via dashboard or Blitz mode) drain sequentially without re-blocking.
    /// </summary>
    public sealed class GamePacingService : IGamePacingService, IDisposable
    {
        private readonly IChatNoiseSettingsService _settingsService;
        private readonly ILogger<GamePacingService> _logger;
        private readonly object _lock = new();
        private DateTime? _lastGameEndedUtc;
        private string? _lastGameName;

        public GamePacingService(
            IChatNoiseSettingsService settingsService,
            ILogger<GamePacingService> logger)
        {
            _settingsService = settingsService;
            _logger = logger;
            _settingsService.SettingsChanged += HandleSettingsChanged;
        }

        public event Action? StateChanged;

        public async Task<GamePacingStatus> GetStatusAsync()
        {
            var snapshot = await _settingsService.GetSnapshotAsync();
            DateTime? lastEnded;
            string? lastName;
            lock (_lock)
            {
                lastEnded = _lastGameEndedUtc;
                lastName = _lastGameName;
            }

            var remaining = ComputeRemainingGapSeconds(snapshot, lastEnded, DateTime.UtcNow);
            return new GamePacingStatus(
                snapshot.PacingMode,
                snapshot.GlobalMinigameGapSeconds,
                snapshot.QuietModeBlocksAutoGames,
                lastEnded,
                lastName,
                remaining);
        }

        public async Task<(bool Allowed, string Reason)> CanStartTimedGameAsync(string gameName, string? triggeredBy, bool isManualDashboardOverride = false)
        {
            var snapshot = await _settingsService.GetSnapshotAsync();
            if (isManualDashboardOverride || snapshot.PacingMode == StreamChatPacingMode.Blitz)
            {
                return (true, string.Empty);
            }

            if (snapshot.PacingMode == StreamChatPacingMode.Quiet && snapshot.QuietModeBlocksAutoGames)
            {
                _logger.LogInformation("Blocked timed game '{Game}' (triggered by {Trigger}) because Stream Chat Mode is Quiet.", gameName, triggeredBy ?? "System");
                return (false, "Stream Chat Mode is currently set to Quiet.");
            }

            DateTime? lastEnded;
            string? lastName;
            lock (_lock)
            {
                lastEnded = _lastGameEndedUtc;
                lastName = _lastGameName;
            }

            var remaining = ComputeRemainingGapSeconds(snapshot, lastEnded, DateTime.UtcNow);
            if (remaining > 0)
            {
                _logger.LogInformation(
                    "Paced timed game '{Game}' (triggered by {Trigger}): {Remaining}s remaining in global gap after '{LastGame}'.",
                    gameName,
                    triggeredBy ?? "System",
                    remaining,
                    lastName ?? "previous game");
                return (false, $"Global game pacing active ({remaining}s remaining after {lastName ?? "previous game"}).");
            }

            return (true, string.Empty);
        }

        public void NotifyGameEnded(string gameName)
        {
            lock (_lock)
            {
                _lastGameEndedUtc = DateTime.UtcNow;
                _lastGameName = string.IsNullOrWhiteSpace(gameName) ? "Minigame" : gameName.Trim();
            }

            StateChanged?.Invoke();
        }

        public void ResetCooldown()
        {
            lock (_lock)
            {
                _lastGameEndedUtc = null;
                _lastGameName = null;
            }

            StateChanged?.Invoke();
        }

        public void Dispose()
        {
            _settingsService.SettingsChanged -= HandleSettingsChanged;
        }

        private void HandleSettingsChanged() => StateChanged?.Invoke();

        private static int ComputeRemainingGapSeconds(ChatNoiseSettingsSnapshot snapshot, DateTime? lastEndedUtc, DateTime nowUtc)
        {
            if (snapshot.PacingMode == StreamChatPacingMode.Blitz || snapshot.GlobalMinigameGapSeconds <= 0 || !lastEndedUtc.HasValue)
            {
                return 0;
            }

            var elapsed = (nowUtc - lastEndedUtc.Value).TotalSeconds;
            var remaining = snapshot.GlobalMinigameGapSeconds - elapsed;
            return remaining > 0 ? (int)Math.Ceiling(remaining) : 0;
        }
    }
}
