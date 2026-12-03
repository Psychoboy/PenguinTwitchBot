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
    /// Coordinates global pacing between timed overlay minigames and raffles.
    /// Pacing gates new automated/action-triggered start requests; sessions already explicitly queued
    /// (for example via dashboard or Blitz mode) drain sequentially without re-blocking.
    /// </summary>
    public sealed class GamePacingService(
        IChatNoiseSettingsService settingsService,
        ILogger<GamePacingService> logger) : IGamePacingService
    {
        private readonly object _lock = new();
        private DateTime? _lastGameEndedUtc;
        private string? _lastGameName;

        public event Action? StateChanged;

        public async Task<GamePacingStatus> GetStatusAsync()
        {
            var snapshot = await settingsService.GetSnapshotAsync();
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
            var snapshot = await settingsService.GetSnapshotAsync();
            if (isManualDashboardOverride || snapshot.PacingMode == StreamChatPacingMode.Blitz)
            {
                return (true, string.Empty);
            }

            if (snapshot.PacingMode == StreamChatPacingMode.Quiet && snapshot.QuietModeBlocksAutoGames)
            {
                logger.LogInformation("Blocked timed game '{Game}' (triggered by {Trigger}) because Stream Chat Mode is Quiet.", gameName, triggeredBy ?? "System");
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
                logger.LogInformation(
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
