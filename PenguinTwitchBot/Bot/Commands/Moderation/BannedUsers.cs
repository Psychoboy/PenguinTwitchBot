using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Repository;
using Timer = System.Timers.Timer;

namespace PenguinTwitchBot.Bot.Commands.Moderation
{
    public class BannedUsers : BaseCommandService, IHostedService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly Timer _timer = new(TimeSpan.FromHours(1).TotalMilliseconds);
        private readonly ITwitchService _twitchService;
        private readonly ILogger<BannedUsers> _logger;

        public BannedUsers(ILogger<BannedUsers> logger, IServiceScopeFactory scopeFactory, IServiceBackbone serviceBackbone, ICommandHandler commandHandler, ITwitchService twitchService, Application.Notifications.IPenguinDispatcher dispatcher) : 
            base(serviceBackbone, commandHandler, "BannedUsers", dispatcher)
        {
            _twitchService = twitchService;
            _logger = logger;
            serviceBackbone.BanEvent += ServiceBackbone_BanEvent;
            _scopeFactory = scopeFactory;
            _timer.Elapsed += OnTimerElapsed;
            _timer.Start();
        }

        private readonly SemaphoreSlim _banLock = new(1, 1);
        private int _timerRunning;

        private async void OnTimerElapsed(object? sender, System.Timers.ElapsedEventArgs e)
        {
            if (Interlocked.CompareExchange(ref _timerRunning, 1, 0) != 0) return;
            try
            {
                await UpdateBannedUsers();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating banned users.");
            }
            finally
            {
                Volatile.Write(ref _timerRunning, 0);
            }
        }

        private async Task UpdateBannedUsers()
        {
            // Held while asking Twitch, so a ban that arrives meanwhile isn't undone by an older list.
            await _banLock.WaitAsync();
            try
            {
                var currentBans = (await _twitchService.GetAllBannedViewers())
                    .Where(x => x.ExpiresAt == null)
                    .DistinctBy(x => x.UserId)
                    .ToDictionary(x => x.UserId, x => x.UserLogin);

                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var saved = (await db.BannedViewers.GetAllAsync()).ToList();
                var outdated = saved.Where(x => !currentBans.ContainsKey(x.UserId)).ToList();
                var kept = saved.Except(outdated).ToList();
                foreach (var ban in kept) ban.Username = currentBans[ban.UserId];
                db.BannedViewers.RemoveRange(outdated);

                var missing = currentBans.Keys.Except(kept.Select(x => x.UserId)).ToList();
                await db.BannedViewers.AddRangeAsync(missing.Select(x => new BannedViewer { UserId = x, Username = currentBans[x] }));
                if (outdated.Count + missing.Count > 0)
                {
                    _logger.LogInformation("Banned user list updated: {Added} added, {Removed} removed.", missing.Count, outdated.Count);
                }

                var flagged = (await db.ViewersTime.Find(x => x.banned).Select(x => x.UserId).ToListAsync())
                    .Union(await db.ViewerMessageCounts.Find(x => x.banned).Select(x => x.UserId).ToListAsync())
                    .Union(await db.UserPoints.Find(x => x.Banned).Select(x => x.UserId).ToListAsync());
                await SetBannedFlags(db, flagged.Where(x => !currentBans.ContainsKey(x)), false);
                await SetBannedFlags(db, missing, true);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "Failed getting banned users.");
            }
            finally
            {
                _banLock.Release();
            }
        }

        private async Task ServiceBackbone_BanEvent(object? sender, Events.BanEventArgs e)
        {
            if (!e.IsUnBan && e.BanEndsAt != null) return;

            await _banLock.WaitAsync();
            try
            {
                await ApplyBanEvent(e);
            }
            finally
            {
                _banLock.Release();
            }
        }

        private async Task ApplyBanEvent(Events.BanEventArgs e)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var saved = await db.BannedViewers.Find(x => x.UserId == e.UserId).ToListAsync();
            if (e.IsUnBan)
            {
                db.BannedViewers.RemoveRange(saved);
            }
            else if (saved.Count == 0)
            {
                await db.BannedViewers.AddAsync(new BannedViewer { UserId = e.UserId, Username = e.Name });
            }
            await SetBannedFlags(db, [e.UserId], !e.IsUnBan);
            await db.SaveChangesAsync();
        }

        private static async Task SetBannedFlags(IUnitOfWork db, IEnumerable<string> userIds, bool banned)
        {
            foreach (var ids in userIds.Chunk(500))
            {
                foreach (var row in await db.ViewersTime.Find(x => ids.Contains(x.UserId)).ToListAsync()) row.banned = banned;
                foreach (var row in await db.ViewerMessageCounts.Find(x => ids.Contains(x.UserId)).ToListAsync()) row.banned = banned;
                foreach (var row in await db.UserPoints.Find(x => ids.Contains(x.UserId)).ToListAsync()) row.Banned = banned;
            }
        }

        public override Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            return Task.FromResult(CommandResult.NoOp());
        }

        public override async Task Register()
        {
            await UpdateBannedUsers();
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Starting {moduledname}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
