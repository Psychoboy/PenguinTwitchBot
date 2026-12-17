using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Models.Giveaway;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Moderation
{
    /// <summary>
    /// Finds the Twitch UserId for rows saved by name before those tables had one.
    /// Known viewers come first. If none or several fit, Twitch decides who has the name now.
    /// Names that still fit nobody are left unmatched for the streamer to fix.
    /// </summary>
    public sealed class UserIdBackfillService(
        IServiceScopeFactory scopeFactory,
        ITwitchService twitchService,
        ILogger<UserIdBackfillService> logger) : BackgroundService
    {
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
            while (!await TryMatchFromTwitchAsync(stoppingToken))
            {
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }

        private async Task<bool> TryMatchFromTwitchAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await MatchFromTwitchAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error matching saved names on Twitch.");
                return false;
            }
        }

        internal async Task MatchFromViewersAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var rows = await LoadUnmatchedAsync(db, cancellationToken);
            var winners = await db.GiveawayWinners.Find(x => x.UserId == "").ToListAsync(cancellationToken);

            var names = rows.Logins.Concat(winners.Select(x => Login(x.Username))).Distinct().ToList();
            if (names.Count == 0) return;

            var viewers = await db.Viewers
                .Find(x => names.Contains(x.Username) && x.UserId != "")
                .Select(x => new { x.Username, x.UserId })
                .ToListAsync(cancellationToken);
            var ids = viewers
                .GroupBy(x => Login(x.Username))
                .Where(x => x.Select(v => v.UserId).Distinct().Count() == 1)
                .ToDictionary(x => x.Key, x => x.First().UserId);

            foreach (var row in winners) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            await ApplyAsync(db, rows, ids, cancellationToken);
        }

        // Winners aren't looked up on Twitch: every winner was a viewer, so a name nobody here
        // has any more may belong to a stranger by now.
        internal async Task<bool> MatchFromTwitchAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var rows = await LoadUnmatchedAsync(db, cancellationToken);

            var ids = new Dictionary<string, string>();
            foreach (var batch in rows.Logins.Where(IsValidLogin).Chunk(100))
            {
                var users = await twitchService.GetUsers([.. batch]);
                if (users == null) return false;
                foreach (var user in users)
                {
                    if (user != null) ids[Login(user.Login)] = user.Id;
                }
            }
            await ApplyAsync(db, rows, ids, cancellationToken);

            var unmatched = rows.Exclusions.Count(x => x.UserId.Length == 0);
            if (unmatched > 0)
            {
                logger.LogWarning("{Count} giveaway exclusions don't match a Twitch account. Check the Giveaway Exclusions page.", unmatched);
            }
            return true;
        }

        private static async Task<UnmatchedRows> LoadUnmatchedAsync(IUnitOfWork db, CancellationToken cancellationToken) => new(
            await db.GiveawayExclusions.Find(x => x.UserId == "").ToListAsync(cancellationToken),
            await db.UserRegisteredVoices.Find(x => x.UserId == "").ToListAsync(cancellationToken),
            await db.GiveawayEntries.Find(x => x.UserId == "").ToListAsync(cancellationToken));

        private static async Task ApplyAsync(IUnitOfWork db, UnmatchedRows rows, Dictionary<string, string> ids, CancellationToken cancellationToken)
        {
            foreach (var row in rows.Exclusions) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            foreach (var row in rows.Voices) row.UserId = ids.GetValueOrDefault(Login(row.Username), "");
            foreach (var row in rows.Entries)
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

        private static string Login(string name) => UsernameNormalizer.Normalize(name).TrimStart('@');

        // Twitch rejects the whole request if one name can't be a login.
        private static bool IsValidLogin(string login) =>
            login.Length is >= 2 and <= 25 && login.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

        private sealed record UnmatchedRows(List<GiveawayExclusion> Exclusions, List<UserRegisteredVoice> Voices, List<GiveawayEntry> Entries)
        {
            public IEnumerable<string> Logins => Exclusions.Select(x => x.Username)
                .Concat(Voices.Select(x => x.Username))
                .Concat(Entries.Select(x => x.Username))
                .Select(Login)
                .Distinct();
        }
    }
}
