using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Database.Bot.Core.Database;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public interface IFishingHabitsService
    {
        Task<FishingPricingSettings> GetPricingSettings();
        Task SavePricingSettings(FishingPricingSettings settings);
        Task<(FishingHabits Habits, FishingHabitsSource Source)> GetHabits(int historyDays);
        Task<FishingHabits?> GetSavedHabits();

        /// <returns>The saved habits, or null when nobody has fished recently.</returns>
        Task<FishingHabits?> SaveHabits();

        /// <summary>Saves habits before history is deleted, unless that would replace them with a thinner record.</summary>
        Task SaveHabitsBeforeReset();
    }

    public class FishingHabitsService(IServiceScopeFactory scopeFactory, IGameSettingsService gameSettingsService) : IFishingHabitsService
    {
        public const int MinimumStreams = 8;
        private const string GameName = "Fishing";
        private const string PricingSettingsKey = "PricingSettingsJson";
        private const string SavedHabitsKey = "SavedHabitsJson";

        public async Task<FishingPricingSettings> GetPricingSettings() =>
            (await Load<FishingPricingSettings>(PricingSettingsKey) ?? new FishingPricingSettings()).Normalize();

        public Task SavePricingSettings(FishingPricingSettings settings) =>
            gameSettingsService.SetStringSetting(GameName, PricingSettingsKey, JsonSerializer.Serialize(settings.Normalize()));

        public Task<FishingHabits?> GetSavedHabits() => Load<FishingHabits>(SavedHabitsKey);

        public async Task<(FishingHabits Habits, FishingHabitsSource Source)> GetHabits(int historyDays)
        {
            var recent = await CalculateRecent(historyDays);
            if (recent?.Streams >= MinimumStreams) return (recent, FishingHabitsSource.Recent);

            var saved = await GetSavedHabits();
            if (saved != null) return (saved, FishingHabitsSource.Saved);

            return recent != null
                ? (recent, FishingHabitsSource.Recent)
                : (FishingHabits.CreateDefault(DateTime.UtcNow), FishingHabitsSource.Default);
        }

        public async Task<FishingHabits?> SaveHabits()
        {
            var habits = await CalculateRecent((await GetPricingSettings()).HistoryDays);
            if (habits != null) await Store(habits);
            return habits;
        }

        public async Task SaveHabitsBeforeReset()
        {
            var habits = await CalculateRecent((await GetPricingSettings()).HistoryDays);
            if (habits == null) return;
            if (habits.Streams >= MinimumStreams || await GetSavedHabits() == null) await Store(habits);
        }

        private Task Store(FishingHabits habits) =>
            gameSettingsService.SetStringSetting(GameName, SavedHabitsKey, JsonSerializer.Serialize(habits));

        private async Task<T?> Load<T>(string key) where T : class
        {
            var json = await gameSettingsService.GetStringSetting(GameName, key, string.Empty);
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<T>(json);
        }

        private async Task<FishingHabits?> CalculateRecent(int historyDays)
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            var from = now.AddDays(-historyDays);

            var catches = await context.FishCatches.AsNoTracking()
                .Where(x => x.CaughtAt >= from)
                .Select(x => new { x.UserId, x.CaughtAt, x.FrenzyActive, x.BoostModeActive })
                .ToListAsync();
            var snaps = await context.FishingSnapEvents.AsNoTracking()
                .Where(x => x.SnappedAt >= from)
                .Select(x => new { x.UserId, x.SnappedAt })
                .ToListAsync();

            return FishingHabits.Calculate(
                catches.Select(x => (x.UserId, x.CaughtAt)).Concat(snaps.Select(x => (x.UserId, x.SnappedAt))),
                catches.Where(x => x.FrenzyActive.HasValue).Select(x => x.FrenzyActive == true || x.BoostModeActive == true).ToList(),
                now);
        }
    }
}
