using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public static class FishingSeasonBoards
    {
        public const string Gold = "Gold";
        public const string Catches = "Catches";
        public const string MostValuable = "MostValuable";
        public const string Heaviest = "Heaviest";
        public const string SnapLoss = "SnapLoss";

        public static readonly IReadOnlyList<string> All = [Gold, Catches, MostValuable, Heaviest, SnapLoss];

        public static string Format(string board, double value) => board switch
        {
            Catches => $"{value:N0} catches",
            Heaviest => $"{value:0.##} kg",
            SnapLoss => $"{value:N0}g lost",
            _ => $"{value:N0}g"
        };
    }

    public interface IFishingSeasonService
    {
        /// <summary>When the running season began: the end of the last one, or null when none has ended.</summary>
        Task<(Guid? PreviousSeasonId, DateTime StartUtc)> GetCurrentStartAsync();

        /// <summary>The running season as it would be saved now. Nothing is stored.</summary>
        Task<FishingSeason> PreviewAsync(int perBoard);

        /// <summary>Saves the standings and clears all player data together, so a failure changes nothing.</summary>
        Task<FishingSeason> EndSeasonAsync(string name);

        Task<List<FishingSeason>> GetSeasonsAsync();
        Task<FishingSeason?> GetSeasonAsync(Guid id);
        Task<List<FishingSeasonPlayer>> GetPlayerSeasonsAsync(string userId);
    }

    public sealed class FishingSeasonService(
        IServiceScopeFactory scopeFactory,
        IFishingHabitsService habits,
        IDefaultCommandTriggerService triggers,
        IDisplayNameResolver names,
        ILogger<FishingSeasonService> logger) : IFishingSeasonService
    {
        public const int StandingsPerBoard = 100;

        private readonly SemaphoreSlim _lock = new(1, 1);

        public async Task<(Guid? PreviousSeasonId, DateTime StartUtc)> GetCurrentStartAsync()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await GetCurrentStartAsync(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        }

        private static async Task<(Guid? PreviousSeasonId, DateTime StartUtc)> GetCurrentStartAsync(IUnitOfWork db)
        {
            var last = await db.FishingSeasons.Query().AsNoTracking().OrderByDescending(x => x.EndedAtUtc).FirstOrDefaultAsync();
            return (last?.Id, last?.EndedAtUtc ?? DateTime.UnixEpoch);
        }

        public async Task<FishingSeason> PreviewAsync(int perBoard)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await BuildAsync(scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), string.Empty, perBoard);
        }

        public async Task<FishingSeason> EndSeasonAsync(string name)
        {
            await habits.SaveHabitsBeforeReset();

            FishingSeason season;
            await _lock.WaitAsync();
            try
            {
                season = await SaveAndResetAsync(name.Trim());
            }
            finally { _lock.Release(); }

            logger.LogInformation("Ended fishing season {Season} with {Players} players", Helpers.LogSanitizer.Clean(season.Name), season.PlayerCount);
            await TriggerEndedAsync(season);
            return season;
        }

        private async Task<FishingSeason> SaveAndResetAsync(string name)
        {
            await using var strategyScope = scopeFactory.CreateAsyncScope();
            var strategy = strategyScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                // A retry needs a clean context.
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                await using var transaction = await db.BeginTransactionAsync();

                var season = await BuildAsync(db, name, StandingsPerBoard);
                await db.FishingSeasons.AddAsync(season);
                await db.SaveChangesAsync();

                // FishingTournamentCatches keep their own copy of the catch, so tournament history survives.
                await db.FishCatches.ExecuteDeleteAllAsync();
                await db.FishingGolds.ExecuteDeleteAllAsync();
                await db.UserFishingBoosts.ExecuteDeleteAllAsync();
                await db.FishingSnapEvents.ExecuteDeleteAllAsync();
                await db.FishingRepairEvents.ExecuteDeleteAllAsync();

                await transaction.CommitAsync();
                return season;
            });
        }

        private async Task<FishingSeason> BuildAsync(IUnitOfWork db, string name, int perBoard)
        {
            var now = DateTime.UtcNow;
            var catches = db.FishCatches.Query().AsNoTracking();
            var players = await catches
                .GroupBy(c => c.UserId)
                .Select(g => new
                {
                    UserId = g.Key,
                    Username = g.OrderByDescending(c => c.CaughtAt).First().Username ?? string.Empty,
                    Gold = g.Sum(c => (long)c.GoldEarned),
                    Catches = g.Count(),
                    Species = g.Select(c => c.FishTypeId).Distinct().Count(),
                    Heaviest = g.Max(c => c.Weight)
                })
                .OrderByDescending(x => x.Gold)
                .ToListAsync();
            var snaps = await db.FishingSnapEvents.Query().AsNoTracking()
                .GroupBy(e => e.UserId)
                .Select(g => new { UserId = g.Key, Username = g.Max(e => e.Username) ?? string.Empty, Lost = g.Sum(e => (long)e.TotalGoldLost), Items = g.Sum(e => e.LostItemCount) })
                .OrderByDescending(x => x.Lost).ThenByDescending(x => x.Items)
                .Take(perBoard)
                .ToListAsync();
            var mostValuable = await TopCatchesAsync(catches.OrderByDescending(c => c.GoldEarned).ThenByDescending(c => c.CaughtAt), perBoard);
            var heaviest = await TopCatchesAsync(catches.OrderByDescending(c => c.Weight).ThenBy(c => c.CaughtAt), perBoard);
            var heaviestFish = (await (from c in catches
                                       join best in catches.GroupBy(x => x.UserId).Select(g => new { UserId = g.Key, Weight = g.Max(x => x.Weight) })
                                           on new { c.UserId, c.Weight } equals new { best.UserId, best.Weight }
                                       select new { c.UserId, Fish = c.FishType!.Name }).ToListAsync())
                .GroupBy(x => x.UserId)
                .ToDictionary(x => x.Key, x => x.First().Fish);

            var displayNames = await names.ByUserIdsAsync(players.Select(x => x.UserId).Concat(snaps.Select(x => x.UserId)));
            var (_, start) = await GetCurrentStartAsync(db);
            var firstCatch = await catches.MinAsync(c => (DateTime?)c.CaughtAt);
            var season = new FishingSeason
            {
                Id = Guid.CreateVersion7(),
                Name = name,
                StartedAtUtc = firstCatch ?? (start == DateTime.UnixEpoch ? now : start),
                EndedAtUtc = now,
                PlayerCount = players.Count,
                TotalCatches = players.Sum(x => x.Catches),
                TotalGold = players.Sum(x => x.Gold)
            };
            season.Players = [.. players.Select((x, index) => new FishingSeasonPlayer
            {
                Id = Guid.CreateVersion7(),
                UserId = x.UserId,
                Username = displayNames.Get(x.UserId, x.Username),
                GoldRank = index + 1,
                Gold = x.Gold,
                Catches = x.Catches,
                Species = x.Species,
                HeaviestWeight = x.Heaviest,
                HeaviestFishName = heaviestFish.GetValueOrDefault(x.UserId, string.Empty)
            })];

            season.Standings =
            [
                .. players.Take(perBoard).Select((x, i) => Standing(FishingSeasonBoards.Gold, i, x.UserId, x.Username, x.Gold)),
                .. players.OrderByDescending(x => x.Catches).ThenByDescending(x => x.Gold).Take(perBoard)
                    .Select((x, i) => Standing(FishingSeasonBoards.Catches, i, x.UserId, x.Username, x.Catches)),
                .. mostValuable.Select((x, i) => Standing(FishingSeasonBoards.MostValuable, i, x.UserId, x.Username, x.Gold, x.Fish, x.Stars)),
                .. heaviest.Select((x, i) => Standing(FishingSeasonBoards.Heaviest, i, x.UserId, x.Username, x.Weight, x.Fish, x.Stars)),
                .. snaps.Select((x, i) => Standing(FishingSeasonBoards.SnapLoss, i, x.UserId, x.Username, x.Lost))
            ];
            return season;

            FishingSeasonStanding Standing(string board, int index, string userId, string username, double value, string? fish = null, int? stars = null) => new()
            {
                Id = Guid.CreateVersion7(),
                Board = board,
                Rank = index + 1,
                UserId = userId,
                Username = displayNames.Get(userId, username),
                Value = value,
                FishName = fish,
                Stars = stars
            };
        }

        private static async Task<List<(string UserId, string Username, string Fish, int Stars, double Weight, int Gold)>> TopCatchesAsync(IQueryable<FishCatch> ordered, int count) =>
            [.. (await ordered.Take(count)
                .Select(c => new { c.UserId, c.Username, Fish = c.FishType!.Name, c.Stars, c.Weight, c.GoldEarned })
                .ToListAsync())
                .Select(c => (c.UserId, c.Username, c.Fish ?? "Unknown", c.Stars, c.Weight, c.GoldEarned))];

        public async Task<List<FishingSeason>> GetSeasonsAsync()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var seasons = await db.FishingSeasons.Query().AsNoTracking()
                .Include(x => x.Standings.Where(s => s.Rank <= 3 && s.Board == FishingSeasonBoards.Gold))
                .OrderByDescending(x => x.EndedAtUtc)
                .ToListAsync();
            await ResolveNamesAsync(seasons.SelectMany(x => x.Standings));
            return seasons;
        }

        public async Task<FishingSeason?> GetSeasonAsync(Guid id)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var season = await db.FishingSeasons.Query().AsNoTracking().Include(x => x.Standings).FirstOrDefaultAsync(x => x.Id == id);
            if (season != null) await ResolveNamesAsync(season.Standings);
            return season;
        }

        public async Task<List<FishingSeasonPlayer>> GetPlayerSeasonsAsync(string userId)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishingSeasonPlayers.Find(x => x.UserId == userId).AsNoTracking()
                .Include(x => x.FishingSeason)
                .OrderByDescending(x => x.FishingSeason!.EndedAtUtc)
                .ToListAsync();
        }

        private async Task ResolveNamesAsync(IEnumerable<FishingSeasonStanding> standings)
        {
            var rows = standings.ToList();
            var current = await names.ByUserIdsAsync(rows.Select(x => x.UserId));
            foreach (var row in rows) row.Username = current.Get(row.UserId, row.Username);
        }

        private async Task TriggerEndedAsync(FishingSeason season)
        {
            var top = season.Standings.Where(x => x.Board == FishingSeasonBoards.Gold).OrderBy(x => x.Rank).Take(3).ToList();
            var champion = top.FirstOrDefault();
            await triggers.TriggerDefaultCommandEventAsync("fishstats", DefaultCommandEventTypes.FishingSeasonEnded,
                new CommandEventArgs
                {
                    Command = "fishstats",
                    UserId = champion?.UserId ?? string.Empty,
                    Name = champion?.Username ?? "system",
                    DisplayName = champion?.Username ?? "System"
                },
                new Dictionary<string, string>
                {
                    ["Season"] = season.Name,
                    ["First"] = NameAt(0),
                    ["Second"] = NameAt(1),
                    ["Third"] = NameAt(2),
                    ["FirstGold"] = (champion?.Value ?? 0).ToString("0", CultureInfo.InvariantCulture),
                    ["PlayerCount"] = season.PlayerCount.ToString(CultureInfo.InvariantCulture),
                    ["TotalCatches"] = season.TotalCatches.ToString(CultureInfo.InvariantCulture)
                });

            string NameAt(int index) => index < top.Count ? top[index].Username : string.Empty;
        }
    }
}
