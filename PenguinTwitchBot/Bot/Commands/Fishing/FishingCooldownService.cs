using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingCooldownStatus(
        bool IsOnCooldown,
        int RemainingSeconds,
        int ActiveCooldownSeconds,
        bool IsTournamentActive,
        DateTime? ExpiresAtUtc);

    public interface IFishingCooldownService
    {
        Task<FishingCooldownStatus> GetStatusAsync(string userId);
        Task<FishingCooldownStatus> TryAcquireCastAsync(string userId);
        void ClearUserCooldown(string userId);
    }

    public sealed class FishingCooldownService(IFishingService fishingService) : IFishingCooldownService
    {
        private const int PruneThreshold = 64;
        private readonly Dictionary<string, DateTime> _userCooldowns = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new();

        public async Task<FishingCooldownStatus> GetStatusAsync(string userId)
        {
            var (cooldownSeconds, isTournamentActive) = await ResolveActiveCooldownSecondsAsync();
            if (string.IsNullOrWhiteSpace(userId) || cooldownSeconds <= 0)
            {
                return new FishingCooldownStatus(false, 0, cooldownSeconds, isTournamentActive, null);
            }

            var key = userId.Trim();
            var now = DateTime.UtcNow;
            lock (_lock)
            {
                if (TryGetActiveExpiryLocked(key, now, cooldownSeconds, out var expiresAt, out var remaining))
                {
                    return new FishingCooldownStatus(true, remaining, cooldownSeconds, isTournamentActive, expiresAt);
                }
            }

            return new FishingCooldownStatus(false, 0, cooldownSeconds, isTournamentActive, null);
        }

        public async Task<FishingCooldownStatus> TryAcquireCastAsync(string userId)
        {
            var (cooldownSeconds, isTournamentActive) = await ResolveActiveCooldownSecondsAsync();
            if (string.IsNullOrWhiteSpace(userId) || cooldownSeconds <= 0)
            {
                return new FishingCooldownStatus(false, 0, cooldownSeconds, isTournamentActive, null);
            }

            var key = userId.Trim();
            var now = DateTime.UtcNow;

            lock (_lock)
            {
                if (TryGetActiveExpiryLocked(key, now, cooldownSeconds, out var existingExpiry, out var remaining))
                {
                    return new FishingCooldownStatus(true, remaining, cooldownSeconds, isTournamentActive, existingExpiry);
                }

                if (_userCooldowns.Count >= PruneThreshold)
                {
                    PruneExpiredLocked(now);
                }

                var newExpiry = now.AddSeconds(cooldownSeconds);
                _userCooldowns[key] = newExpiry;
                return new FishingCooldownStatus(false, 0, cooldownSeconds, isTournamentActive, newExpiry);
            }
        }

        public void ClearUserCooldown(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            lock (_lock)
            {
                _userCooldowns.Remove(userId.Trim());
            }
        }

        private bool TryGetActiveExpiryLocked(string key, DateTime now, int cooldownSeconds, out DateTime expiresAt, out int remainingSeconds)
        {
            if (_userCooldowns.TryGetValue(key, out expiresAt))
            {
                if (expiresAt > now)
                {
                    // If a tournament just started with a shorter cooldown than the remaining normal cooldown, persist the shortened expiry atomically
                    if ((expiresAt - now).TotalSeconds > cooldownSeconds)
                    {
                        expiresAt = now.AddSeconds(cooldownSeconds);
                        _userCooldowns[key] = expiresAt;
                    }

                    remainingSeconds = Math.Max(1, (int)Math.Ceiling((expiresAt - now).TotalSeconds));
                    return true;
                }

                _userCooldowns.Remove(key);
            }

            expiresAt = default;
            remainingSeconds = 0;
            return false;
        }

        private void PruneExpiredLocked(DateTime now)
        {
            List<string>? expiredKeys = null;
            foreach (var kvp in _userCooldowns)
            {
                if (kvp.Value <= now)
                {
                    expiredKeys ??= [];
                    expiredKeys.Add(kvp.Key);
                }
            }

            if (expiredKeys != null)
            {
                foreach (var key in expiredKeys)
                {
                    _userCooldowns.Remove(key);
                }
            }
        }

        private async Task<(int CooldownSeconds, bool IsTournamentActive)> ResolveActiveCooldownSecondsAsync()
        {
            var settings = await fishingService.GetSettings();
            var tournaments = await fishingService.GetCurrentFishingTournaments();
            var isTournamentActive = tournaments.Any(t => t.Status == FishingTournamentStatus.Active);

            var rawSeconds = isTournamentActive
                ? settings?.TournamentCooldownSeconds ?? 0
                : settings?.NormalCooldownSeconds ?? 0;

            return (Math.Max(0, rawSeconds), isTournamentActive);
        }
    }
}
