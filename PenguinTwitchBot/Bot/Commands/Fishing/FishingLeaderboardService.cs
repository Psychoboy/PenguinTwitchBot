using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public class FishingLeaderboardService : IFishingLeaderboardService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FishingLeaderboardService> _logger;
        private readonly IDisplayNameResolver? _displayNameResolver;

        public FishingLeaderboardService(IServiceScopeFactory scopeFactory, ILogger<FishingLeaderboardService> logger, IDisplayNameResolver? displayNameResolver = null)
        {
            _displayNameResolver = displayNameResolver;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        private async Task<IReadOnlyDictionary<string, string>> ResolveNamesAsync(IEnumerable<string> userIds) =>
            _displayNameResolver == null ? new Dictionary<string, string>() : await _displayNameResolver.ByUserIdsAsync(userIds);

        public async Task<List<LeaderPosition>> GetTotalGoldLeaderboard(int count = 50)
        {
            count = Math.Max(1, Math.Min(count, 1000)); // Clamp between 1 and 1000

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Use the most recent username for display
            var topPlayers = await db.FishCatches.Query()
                .AsNoTracking()
                .GroupBy(c => c.UserId)
                .Select(g => new 
                { 
                    UserId = g.Key,
                    g.OrderByDescending(c => c.CaughtAt).First().Username,
                    TotalGoldEarned = g.Sum(c => c.GoldEarned) 
                })
                .OrderByDescending(g => g.TotalGoldEarned)
                .Take(count)
                .ToListAsync();

            var names = await ResolveNamesAsync(topPlayers.Select(p => p.UserId));
            var leaderboard = topPlayers.Select((player, index) => new LeaderPosition
            {
                Rank = index + 1,
                UserId = player.UserId,
                Name = names.Get(player.UserId, player.Username),
                Amount = player.TotalGoldEarned
            }).ToList();

            return leaderboard;
        }

        public async Task<List<SnapLossLeaderboardPosition>> GetSnapLossLeaderboard(int count = 50)
        {
            count = Math.Max(1, Math.Min(count, 1000)); // Clamp between 1 and 1000

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var topPlayers = await db.FishingSnapEvents.Query()
                .AsNoTracking()
                .GroupBy(e => e.UserId)
                .Select(g => new
                {
                    UserId = g.Key,
                    g.OrderByDescending(e => e.SnappedAt).First().Username,
                    TotalGoldLost = g.Sum(e => e.TotalGoldLost),
                    TotalItemsLost = g.Sum(e => e.LostItemCount),
                    SnapCount = g.Count()
                })
                .OrderByDescending(g => g.TotalGoldLost)
                .ThenByDescending(g => g.TotalItemsLost)
                .Take(count)
                .ToListAsync();

            var names = await ResolveNamesAsync(topPlayers.Select(p => p.UserId));
            var leaderboard = topPlayers.Select((player, index) => new SnapLossLeaderboardPosition
            {
                Rank = index + 1,
                UserId = player.UserId,
                Name = names.Get(player.UserId, player.Username),
                TotalGoldLost = player.TotalGoldLost,
                TotalItemsLost = player.TotalItemsLost,
                SnapCount = player.SnapCount
            }).ToList();

            return leaderboard;
        }

        public async Task<List<FishCatch>> GetMostValuableCatchesLeaderboard(int count = 50)
        {
            count = Math.Max(1, Math.Min(count, 1000)); // Clamp between 1 and 1000

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Get top catches by gold earned
            var topCatches = await db.FishCatches.Query()
                .Include(c => c.FishType)
                .OrderByDescending(c => c.GoldEarned)
                .ThenByDescending(c => c.CaughtAt)
                .Take(count)
                .ToListAsync();

            return topCatches;
        }

        public async Task<List<FishCatch>> GetRecentCatches(int count = 50)
        {
            count = Math.Max(1, Math.Min(count, 1000)); // Clamp between 1 and 1000

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Get most recent catches globally
            var recentCatches = await db.FishCatches.Query()
                .Include(c => c.FishType)
                .OrderByDescending(c => c.CaughtAt)
                .Take(count)
                .ToListAsync();

            return recentCatches;
        }

        public async Task<List<FishCatch>> GetUserRecentCatches(string userId, int count = 50)
        {
            count = Math.Max(1, Math.Min(count, 1000)); // Clamp between 1 and 1000

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Get most recent catches for specific user
            var userCatches = await db.FishCatches
                .Find(c => c.UserId == userId)
                .Include(c => c.FishType)
                .OrderByDescending(c => c.CaughtAt)
                .Take(count)
                .ToListAsync();

            return userCatches;
        }
    }
}
