using System.Text.RegularExpressions;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Moderation
{
    /// <summary>
    /// Finds the Twitch UserId for rows saved by name before those tables had one.
    /// Names that fit nobody, or more than one viewer, are left unmatched for the streamer to fix.
    /// </summary>
    public sealed partial class UserIdBackfillService(
        IServiceScopeFactory scopeFactory,
        ITwitchService twitchService,
        ILogger<UserIdBackfillService> logger) : BackgroundService
    {
        private const int MaxTwitchAttempts = 12;
        private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

        public override async Task StartAsync(CancellationToken cancellationToken)
        {
            try
            {
                await MatchFromViewersAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error matching saved names to viewers.");
            }
            await base.StartAsync(cancellationToken);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            for (var attempt = 0; attempt < MaxTwitchAttempts; attempt++)
            {
                try
                {
                    if (await MatchFromTwitchAsync(stoppingToken)) return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Error matching saved names on Twitch.");
                }
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }

        internal async Task MatchFromViewersAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var exclusions = await db.GiveawayExclusions.Find(x => x.UserId == "").ToListAsync(cancellationToken);
            var voices = await db.UserRegisteredVoices.Find(x => x.UserId == "").ToListAsync(cancellationToken);
            var winners = await db.GiveawayWinners.Find(x => x.UserId == "").ToListAsync(cancellationToken);
            var entries = await db.GiveawayEntries.Find(x => x.UserId == "").ToListAsync(cancellationToken);

            var names = exclusions.Select(x => x.Username)
                .Concat(voices.Select(x => x.Username))
                .Concat(winners.Select(x => x.Username))
                .Concat(entries.Select(x => x.Username))
                .Select(Login)
                .Distinct()
                .ToList();
            if (names.Count == 0) return;

            var viewers = await db.Viewers
                .Find(x => names.Contains(x.Username) && x.UserId != "")
                .Select(x => new { x.Username, x.UserId })
                .ToListAsync(cancellationToken);
            var ids = viewers
                .GroupBy(x => Login(x.Username))
                .Where(x => x.Select(v => v.UserId).Distinct().Count() == 1)
                .ToDictionary(x => x.Key, x => x.First().UserId);

            foreach (var row in exclusions) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            foreach (var row in voices) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            foreach (var row in winners) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            foreach (var row in entries)
            {
                if (!ids.TryGetValue(Login(row.Username), out var userId)) continue;
                var current = await db.GiveawayEntries.Find(x => x.UserId == userId).FirstOrDefaultAsync(cancellationToken);
                if (current == null)
                {
                    row.UserId = userId;
                }
                else
                {
                    current.Tickets += row.Tickets;
                    db.GiveawayEntries.Remove(row);
                }
            }
            await db.SaveChangesAsync();
        }

        // Winners aren't looked up on Twitch: every winner was a viewer, so a name nobody here
        // has any more may belong to a stranger by now.
        internal async Task<bool> MatchFromTwitchAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var exclusions = await db.GiveawayExclusions.Find(x => x.UserId == "").ToListAsync(cancellationToken);
            var voices = await db.UserRegisteredVoices.Find(x => x.UserId == "").ToListAsync(cancellationToken);

            var logins = exclusions.Select(x => x.Username)
                .Concat(voices.Select(x => x.Username))
                .Select(Login)
                .Where(x => LoginPattern().IsMatch(x))
                .Distinct();
            var ids = new Dictionary<string, string>();
            foreach (var batch in logins.Chunk(100))
            {
                var users = await twitchService.GetUsers([.. batch]);
                if (users == null) return false;
                foreach (var user in users)
                {
                    if (user != null) ids[Login(user.Login)] = user.Id;
                }
            }

            foreach (var row in exclusions) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            foreach (var row in voices) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            await db.SaveChangesAsync();

            var unmatched = exclusions.Count(x => x.UserId.Length == 0);
            if (unmatched > 0)
            {
                logger.LogWarning("{Count} giveaway exclusions don't match a Twitch account. Check the Giveaway Exclusions page.", unmatched);
            }
            return true;
        }

        private static string Login(string name) => UsernameNormalizer.Normalize(name).TrimStart('@');

        [GeneratedRegex("^[a-z0-9_]{2,25}$")]
        private static partial Regex LoginPattern();
    }
}
