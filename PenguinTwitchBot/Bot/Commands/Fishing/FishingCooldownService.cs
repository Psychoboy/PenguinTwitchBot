using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingCooldownStatus(
        bool IsOnCooldown,
        int RemainingSeconds,
        int ActiveCooldownSeconds,
        bool IsTournamentActive,
        DateTime? ExpiresAtUtc,
        Guid? AcquisitionId = null);

    public interface IFishingCooldownService
    {
        Task<FishingCooldownStatus> GetStatusAsync(string userId);
        Task<FishingCooldownStatus> TryAcquireCastAsync(string userId);
        void ClearUserCooldown(string userId, Guid? expectedAcquisitionId = null);
    }

    public sealed class FishingCooldownService(IFishingService fishingService) : IFishingCooldownService
    {
        private const int PruneThreshold = 64;
        private readonly Dictionary<string, (DateTime ExpiresAtUtc, Guid AcquisitionId)> _userCooldowns = new(StringComparer.OrdinalIgnoreCase);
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
                if (TryGetActiveExpiryLocked(key, now, cooldownSeconds, out var expiresAt, out var acquisitionId, out var remaining))
                {
                    return new FishingCooldownStatus(true, remaining, cooldownSeconds, isTournamentActive, expiresAt, acquisitionId);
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
                if (TryGetActiveExpiryLocked(key, now, cooldownSeconds, out var existingExpiry, out var existingId, out var remaining))
                {
                    return new FishingCooldownStatus(true, remaining, cooldownSeconds, isTournamentActive, existingExpiry, existingId);
                }

                if (_userCooldowns.Count >= PruneThreshold)
                {
                    PruneExpiredLocked(now);
                }

                var newExpiry = now.AddSeconds(cooldownSeconds);
                var newAcquisitionId = Guid.NewGuid();
                _userCooldowns[key] = (newExpiry, newAcquisitionId);
                return new FishingCooldownStatus(false, 0, cooldownSeconds, isTournamentActive, newExpiry, newAcquisitionId);
            }
        }

        public void ClearUserCooldown(string userId, Guid? expectedAcquisitionId = null)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            var key = userId.Trim();
            lock (_lock)
            {
                if (expectedAcquisitionId.HasValue)
                {
                    if (_userCooldowns.TryGetValue(key, out var entry) && entry.AcquisitionId == expectedAcquisitionId.Value)
                    {
                        _userCooldowns.Remove(key);
                    }
                }
                else
                {
                    _userCooldowns.Remove(key);
                }
            }
        }

        private bool TryGetActiveExpiryLocked(string key, DateTime now, int cooldownSeconds, out DateTime expiresAt, out Guid acquisitionId, out int remainingSeconds)
        {
            if (_userCooldowns.TryGetValue(key, out var entry))
            {
                expiresAt = entry.ExpiresAtUtc;
                acquisitionId = entry.AcquisitionId;
                if (expiresAt > now)
                {
                    // If a tournament just started with a shorter cooldown than the remaining normal cooldown, persist the shortened expiry atomically while preserving AcquisitionId
                    if ((expiresAt - now).TotalSeconds > cooldownSeconds)
                    {
                        expiresAt = now.AddSeconds(cooldownSeconds);
                        _userCooldowns[key] = (expiresAt, acquisitionId);
                    }

                    remainingSeconds = Math.Max(1, (int)Math.Ceiling((expiresAt - now).TotalSeconds));
                    return true;
                }

                _userCooldowns.Remove(key);
            }

            expiresAt = default;
            acquisitionId = Guid.Empty;
            remainingSeconds = 0;
            return false;
        }

        private void PruneExpiredLocked(DateTime now)
        {
            List<string>? expiredKeys = null;
            foreach (var kvp in _userCooldowns)
            {
                if (kvp.Value.ExpiresAtUtc <= now)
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
