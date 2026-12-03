using System.Collections.Concurrent;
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
        private readonly ConcurrentDictionary<string, DateTime> _userCooldowns = new(StringComparer.OrdinalIgnoreCase);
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
                if (_userCooldowns.TryGetValue(key, out var expiresAt) && expiresAt > now)
                {
                    // If a tournament just started with a shorter cooldown than the remaining normal cooldown, persist the shortened expiry atomically
                    if ((expiresAt - now).TotalSeconds > cooldownSeconds)
                    {
                        expiresAt = now.AddSeconds(cooldownSeconds);
                        _userCooldowns[key] = expiresAt;
                    }

                    var remaining = Math.Max(1, (int)Math.Ceiling((expiresAt - now).TotalSeconds));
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
                if (_userCooldowns.TryGetValue(key, out var existingExpiry) && existingExpiry > now)
                {
                    if ((existingExpiry - now).TotalSeconds > cooldownSeconds)
                    {
                        existingExpiry = now.AddSeconds(cooldownSeconds);
                        _userCooldowns[key] = existingExpiry;
                    }

                    var remaining = Math.Max(1, (int)Math.Ceiling((existingExpiry - now).TotalSeconds));
                    return new FishingCooldownStatus(true, remaining, cooldownSeconds, isTournamentActive, existingExpiry);
                }

                var newExpiry = now.AddSeconds(cooldownSeconds);
                _userCooldowns[key] = newExpiry;
                return new FishingCooldownStatus(false, 0, cooldownSeconds, isTournamentActive, newExpiry);
            }
        }

        public void ClearUserCooldown(string userId)
        {
            if (!string.IsNullOrWhiteSpace(userId))
            {
                _userCooldowns.TryRemove(userId.Trim(), out _);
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
