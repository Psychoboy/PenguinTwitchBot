using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Commands.Games.Records;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingGoalProgress(FishingGoal Goal, double Current, bool Completed);

    /// <param name="Key">Identifies one run of the period, so a goal completes once in it.</param>
    public sealed record FishingGoalWindow(string Key, DateTime StartUtc);

    public interface IFishingGoalService
    {
        Task<List<FishingGoal>> GetGoalsAsync();
        Task SaveGoalAsync(FishingGoal goal);
        Task DeleteGoalAsync(Guid id);
        Task<int> AddStarterGoalsAsync();

        /// <summary>Completes any goals a saved catch finished. Gold and points are paid here; call <see cref="TriggerCompletedAsync"/> once the catch is shown.</summary>
        Task<List<FishingGoal>> CompleteGoalsAsync(string userId, string username);

        Task TriggerCompletedAsync(string userId, string username, string displayName, FishingGoal goal);
        /// <summary>What a goal pays in points, such as "500 Tickets". Point types that were deleted are left out.</summary>
        Task<IReadOnlyList<string>> DescribePointRewardsAsync(FishingGoal goal);

        Task<List<FishingGoalProgress>> GetProgressAsync(string userId);
        Task<int> GetStreakAsync(string userId);

        /// <summary>Everyone fishing in back to back streams, longest first.</summary>
        Task<List<(string UserId, string Username, int Streams)>> GetStreaksAsync(int count);
    }

    public sealed class FishingGoalService(
        IServiceScopeFactory scopeFactory,
        IFishingService fishingService,
        IFishingSeasonService seasons,
        IChannelStreamService streams,
        IDefaultCommandTriggerService triggers,
        IPointsSystem points,
        ILogger<FishingGoalService> logger,
        TimeProvider? timeProvider = null) : IFishingGoalService
    {
        public const string CommandName = "fishgoals";
        public const int MaxStreak = 200;

        private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
        private readonly SemaphoreSlim _completionLock = new(1, 1);
        private List<FishingGoal>? _goals;

        public async Task<List<FishingGoal>> GetGoalsAsync()
        {
            if (_goals is { } cached) return cached;
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return _goals = await db.FishingGoals.Query().AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync();
        }

        public async Task SaveGoalAsync(FishingGoal goal)
        {
            // A streak already spans streams, so it is reached once a season.
            if (goal.Type == FishingGoalType.Streak) goal.Period = FishingGoalPeriod.Season;
            if (goal.Type != FishingGoalType.SingleWeight) goal.Target = Math.Ceiling(goal.Target);
            goal.Category = string.IsNullOrWhiteSpace(goal.Category) ? null : goal.Category.Trim();

            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            if (goal.Id == Guid.Empty)
            {
                goal.Id = Guid.CreateVersion7();
                await db.FishingGoals.AddAsync(goal);
            }
            else db.FishingGoals.Update(goal);
            await db.SaveChangesAsync();
            _goals = null;
        }

        public async Task DeleteGoalAsync(Guid id)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await db.FishingGoals.Find(x => x.Id == id).ExecuteDeleteAsync();
            _goals = null;
        }

        public async Task<int> AddStarterGoalsAsync()
        {
            var existing = (await GetGoalsAsync()).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var added = 0;
            foreach (var goal in StarterGoals().Where(x => !existing.Contains(x.Name)))
            {
                goal.SortOrder = existing.Count + added;
                await SaveGoalAsync(goal);
                added++;
            }
            return added;
        }

        private static List<FishingGoal> StarterGoals() =>
        [
            new() { Name = "Catch 5 fish", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Stream, Target = 5 },
            new() { Name = "Catch a Rare or better", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Stream, Target = 1, MinRarity = FishRarity.Rare },
            new() { Name = "Catch 3 different fish", Type = FishingGoalType.Species, Period = FishingGoalPeriod.Stream, Target = 3 },
            new() { Name = "Catch 25 fish this week", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Week, Target = 25 },
            new() { Name = "Catch a Legendary or better this week", Type = FishingGoalType.Catches, Period = FishingGoalPeriod.Week, Target = 1, MinRarity = FishRarity.Legendary },
            new() { Name = "Fish 3 streams in a row", Type = FishingGoalType.Streak, Period = FishingGoalPeriod.Season, Target = 3 },
            new() { Name = "Fish 10 streams in a row", Type = FishingGoalType.Streak, Period = FishingGoalPeriod.Season, Target = 10 }
        ];

        public async Task<List<FishingGoal>> CompleteGoalsAsync(string userId, string username)
        {
            var goals = (await GetGoalsAsync()).Where(x => x.Enabled).ToList();
            if (goals.Count == 0) return [];

            var completed = new List<FishingGoal>();
            await _completionLock.WaitAsync();
            try
            {
                var windows = await GetWindowsAsync(goals);
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var done = await GetCompletedAsync(db, userId, windows);
                foreach (var goal in goals)
                {
                    if (!windows.TryGetValue(goal.Period, out var window) || done.Contains((goal.Id, window.Key))) continue;
                    if (await GetCurrentValueAsync(db, goal, window, userId) < goal.Target) continue;

                    await db.FishingGoalCompletions.AddAsync(new FishingGoalCompletion
                    {
                        Id = Guid.CreateVersion7(),
                        FishingGoalId = goal.Id,
                        GoalName = goal.Name,
                        UserId = userId,
                        Username = username,
                        PeriodKey = window.Key,
                        GoldAwarded = goal.GoldReward,
                        CompletedAtUtc = _clock.GetUtcNow().UtcDateTime
                    });
                    await db.SaveChangesAsync();
                    completed.Add(goal);
                    await PayGoldAsync(userId, username, goal);
                    await PayPointsAsync(userId, goal);
                }
            }
            catch (Exception ex)
            {
                // A goal must never cost someone their catch.
                logger.LogError(ex, "Could not check fishing goals for {UserId}", userId);
            }
            finally { _completionLock.Release(); }
            return completed;
        }

        private async Task PayGoldAsync(string userId, string username, FishingGoal goal)
        {
            if (goal.GoldReward <= 0) return;
            try
            {
                if (!await fishingService.AddGoldToUser(userId, username, goal.GoldReward))
                    logger.LogWarning("Could not pay {Gold} gold to {UserId} for a fishing goal", goal.GoldReward, userId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not pay {Gold} gold to {UserId} for a fishing goal", goal.GoldReward, userId);
            }
        }

        private async Task PayPointsAsync(string userId, FishingGoal goal)
        {
            foreach (var (_, pointTypeId, amount) in await GetPointRewardsAsync(goal))
            {
                try
                {
                    await points.AddPointsByUserId(userId, pointTypeId, amount);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Could not pay {Amount} of point type {PointTypeId} to {UserId} for a fishing goal", amount, pointTypeId, userId);
                }
            }
        }

        private async Task<List<(string Name, Guid PointTypeId, long Amount)>> GetPointRewardsAsync(FishingGoal goal)
        {
            var rewards = goal.PointRewards;
            if (rewards.Count == 0) return [];
            var names = (await points.GetPointTypes()).ToDictionary(x => x.Id, x => x.Name);
            return [.. rewards.Where(x => names.ContainsKey(x.PointTypeId)).Select(x => (names[x.PointTypeId], x.PointTypeId, x.Amount))];
        }

        public async Task<IReadOnlyList<string>> DescribePointRewardsAsync(FishingGoal goal) =>
            [.. (await GetPointRewardsAsync(goal)).Select(x => $"{x.Amount.ToString("N0", CultureInfo.InvariantCulture)} {x.Name}")];

        public async Task TriggerCompletedAsync(string userId, string username, string displayName, FishingGoal goal) =>
            await triggers.TriggerDefaultCommandEventAsync(CommandName, DefaultCommandEventTypes.FishingGoalCompleted,
                new CommandEventArgs { Command = CommandName, UserId = userId, Name = username, DisplayName = displayName },
                new Dictionary<string, string>
                {
                    ["Goal"] = goal.Name,
                    ["Period"] = goal.Period.ToString(),
                    ["Target"] = goal.Target.ToString("0.##", CultureInfo.InvariantCulture),
                    ["Gold"] = goal.GoldReward.ToString(CultureInfo.InvariantCulture),
                    ["Points"] = string.Join(", ", await DescribePointRewardsAsync(goal)),
                    ["User"] = username,
                    ["DisplayName"] = displayName,
                    ["UserId"] = userId
                });

        public async Task<List<FishingGoalProgress>> GetProgressAsync(string userId)
        {
            var goals = (await GetGoalsAsync()).Where(x => x.Enabled).ToList();
            if (goals.Count == 0) return [];
            var windows = await GetWindowsAsync(goals);
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var done = await GetCompletedAsync(db, userId, windows);
            var progress = new List<FishingGoalProgress>();
            foreach (var goal in goals)
            {
                var window = windows.GetValueOrDefault(goal.Period);
                var completed = window != null && done.Contains((goal.Id, window.Key));
                var current = window == null ? 0 : await GetCurrentValueAsync(db, goal, window, userId);
                progress.Add(new FishingGoalProgress(goal, completed ? Math.Max(current, goal.Target) : current, completed));
            }
            return progress;
        }

        private static async Task<HashSet<(Guid, string)>> GetCompletedAsync(IUnitOfWork db, string userId, Dictionary<FishingGoalPeriod, FishingGoalWindow> windows)
        {
            var keys = windows.Values.Select(x => x.Key).ToList();
            return [.. (await db.FishingGoalCompletions
                .Find(x => x.UserId == userId && keys.Contains(x.PeriodKey))
                .Select(x => new { x.FishingGoalId, x.PeriodKey })
                .ToListAsync())
                .Select(x => (x.FishingGoalId, x.PeriodKey))];
        }

        private async Task<Dictionary<FishingGoalPeriod, FishingGoalWindow>> GetWindowsAsync(List<FishingGoal> goals)
        {
            var windows = new Dictionary<FishingGoalPeriod, FishingGoalWindow>();
            foreach (var period in goals.Select(x => x.Period).Distinct())
            {
                switch (period)
                {
                    case FishingGoalPeriod.Stream:
                        if (await streams.GetCurrentAsync() is { } stream)
                            windows[period] = new FishingGoalWindow($"stream:{stream.Id:N}", stream.StartedAtUtc);
                        break;
                    case FishingGoalPeriod.Week:
                        var monday = ScoredGames.StartOfWeek(_clock.GetUtcNow().UtcDateTime);
                        windows[period] = new FishingGoalWindow($"week:{monday:yyyy-MM-dd}", monday);
                        break;
                    default:
                        var (previous, start) = await seasons.GetCurrentStartAsync();
                        windows[period] = new FishingGoalWindow($"season:{previous?.ToString("N") ?? "first"}", start);
                        break;
                }
            }
            return windows;
        }

        private async Task<double> GetCurrentValueAsync(IUnitOfWork db, FishingGoal goal, FishingGoalWindow window, string userId)
        {
            if (goal.Type == FishingGoalType.Streak) return await GetStreakAsync(db, userId, (int)Math.Ceiling(goal.Target));

            var catches = db.FishCatches.Find(x => x.UserId == userId && x.CaughtAt >= window.StartUtc);
            if (goal.MinRarity is { } rarity) catches = catches.Where(x => x.FishType!.Rarity >= rarity);
            if (goal.MinStars is { } stars) catches = catches.Where(x => x.Stars >= stars);
            if (goal.Category is { } category)
            {
                var wanted = category.ToLower();
                catches = catches.Where(x => x.FishType!.Categories.Any(c => c.Category.ToLower() == wanted));
            }
            return goal.Type switch
            {
                FishingGoalType.Species => await catches.Select(x => x.FishTypeId).Distinct().CountAsync(),
                FishingGoalType.Gold => await catches.SumAsync(x => (long)x.GoldEarned),
                FishingGoalType.SingleWeight => await catches.MaxAsync(x => (double?)x.Weight) ?? 0,
                _ => await catches.CountAsync()
            };
        }

        public async Task<int> GetStreakAsync(string userId)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await GetStreakAsync(scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), userId, MaxStreak);
        }

        private async Task<int> GetStreakAsync(IUnitOfWork db, string userId, int max)
        {
            // One more than asked for, because the stream that is running may have no catch yet.
            var recent = await streams.GetRecentAsync(Math.Clamp(max, 1, MaxStreak) + 1);
            if (recent.Count == 0) return 0;
            var oldest = recent[^1].StartedAtUtc;
            var times = await db.FishCatches.Find(x => x.UserId == userId && x.CaughtAt >= oldest).Select(x => x.CaughtAt).ToListAsync();
            return CountStreak(recent, times);
        }

        /// <param name="recent">Newest first. A stream lasts until the next one starts.</param>
        public static int CountStreak(IReadOnlyList<ChannelStream> recent, IEnumerable<DateTime> catchTimes)
        {
            var fished = new HashSet<int>();
            foreach (var time in catchTimes)
            {
                for (var i = 0; i < recent.Count; i++)
                {
                    if (time < recent[i].StartedAtUtc) continue;
                    fished.Add(i);
                    break;
                }
            }
            // Not having fished yet in the newest stream doesn't break a streak.
            var streak = fished.Contains(0) ? 1 : 0;
            for (var i = 1; fished.Contains(i); i++) streak++;
            return streak;
        }

        public async Task<List<(string UserId, string Username, int Streams)>> GetStreaksAsync(int count)
        {
            var recent = await streams.GetRecentAsync(MaxStreak);
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var streaks = new Dictionary<string, int>();
            HashSet<string>? active = null;
            for (var i = 0; i < recent.Count; i++)
            {
                var start = recent[i].StartedAtUtc;
                var end = i == 0 ? DateTime.MaxValue.ToUniversalTime() : recent[i - 1].StartedAtUtc;
                var fished = (await db.FishCatches.Find(x => x.CaughtAt >= start && x.CaughtAt < end)
                    .Select(x => x.UserId).Distinct().ToListAsync()).ToHashSet();
                if (active != null) fished.IntersectWith(active);
                foreach (var user in fished) streaks[user] = streaks.GetValueOrDefault(user) + 1;
                // The newest stream may still be running, so missing it ends nobody's streak.
                if (i == 0) continue;
                active = fished;
                if (active.Count == 0) break;
            }
            var top = streaks.OrderByDescending(x => x.Value).ThenBy(x => x.Key).Take(count).ToList();
            var ids = top.Select(x => x.Key).ToList();
            var usernames = await db.FishCatches.Find(x => ids.Contains(x.UserId))
                .GroupBy(x => x.UserId)
                .Select(g => new { UserId = g.Key, Username = g.Max(x => x.Username) })
                .ToDictionaryAsync(x => x.UserId, x => x.Username);
            return [.. top.Select(x => (x.Key, usernames.GetValueOrDefault(x.Key) ?? x.Key, x.Value))];
        }
    }
}
