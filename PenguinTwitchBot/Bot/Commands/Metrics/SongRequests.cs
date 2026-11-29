using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Metrics;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Metrics
{
    public class SongRequests(
        IServiceScopeFactory scopeFactory,
        IServiceBackbone serviceBackbone,
        ICommandHandler commandHandler,
        Application.Notifications.IPenguinDispatcher dispatcher,
        ILogger<SongRequests> logger
            ) : BaseCommandService(serviceBackbone, commandHandler, "SongRequestsMeetrics", dispatcher), IHostedService
    {
        public override Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            return Task.FromResult(CommandResult.NoOp());
        }

        public override Task Register()
        {
            return Task.CompletedTask;
        }

        public async Task<int> IncrementSongCount(Song song)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await db.SongRequestHistory.AddAsync(new SongRequestHistory
            {
                SongId = song.SongId,
                Title = song.Title,
                Duration = song.Duration
            });
            await db.SaveChangesAsync();
            return await db.SongRequestHistory.GetRequestedCountForSong(song.SongId);
        }

        public async Task DecrementSongCount(Song song)
        {

            var songRequestMetric = await GetLastRequestForSong(song);
            if (songRequestMetric == null) return;

            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.SongRequestHistory.Remove(songRequestMetric);
            await db.SaveChangesAsync();
        }

        public async Task<int> GetRequestedCount(Song song)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.SongRequestHistory.GetRequestedCountForSong(song.SongId);
        }

        private async Task<SongRequestHistory?> GetLastRequestForSong(Song song)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.SongRequestHistory.Find(x => x.SongId == song.SongId).OrderByDescending(x => x.RequestDate).FirstOrDefaultAsync();
        }

        public async Task<List<SongRequestHistoryWithRank>> GetTopN(int topN)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.SongRequestHistory.GetTopRequestedSongs(topN);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting {module}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {module}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
