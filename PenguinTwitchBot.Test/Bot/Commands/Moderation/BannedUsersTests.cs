using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.TwitchApi.EventSub;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Test.Helpers;
using PenguinTwitchBot.TwitchApi.Models.Moderation;

namespace PenguinTwitchBot.Test.Bot.Commands.Moderation
{
    public sealed class BannedUsersTests : IDisposable
    {
        private readonly SqliteConnection _connection = SqliteTestDatabase.CreateConnection();
        private readonly DbContextOptions<ApplicationDbContext> _options;
        private readonly ServiceProvider _provider;
        private readonly ITwitchService _twitchService = Substitute.For<ITwitchService>();
        private readonly IServiceBackbone _backbone = Substitute.For<IServiceBackbone>();
        private readonly BannedUsers _sut;

        public BannedUsersTests()
        {
            _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
            using (var db = new ApplicationDbContext(_options)) db.Database.EnsureCreated();

            var services = new ServiceCollection();
            services.AddScoped<IUnitOfWork>(_ => new UnitOfWork(new ApplicationDbContext(_options)));
            _provider = services.BuildServiceProvider();

            _sut = new BannedUsers(
                NullLogger<BannedUsers>.Instance,
                _provider.GetRequiredService<IServiceScopeFactory>(),
                _backbone,
                Substitute.For<ICommandHandler>(),
                _twitchService,
                Substitute.For<IPenguinDispatcher>());
        }

        [Fact]
        public async Task Register_AddsMissingPermanentBansAndFlagsViewer()
        {
            await Seed(db => db.ViewersTime.Add(new ViewerTime { Username = "banned", UserId = "1" }));
            TwitchReturns(new BannedUser("1", "banned", null));

            await _sut.Register();

            await using var db = new ApplicationDbContext(_options);
            Assert.Equal("banned", (await db.BannedViewers.SingleAsync()).Username);
            Assert.True((await db.ViewersTime.SingleAsync()).banned);
        }

        [Fact]
        public async Task Register_IgnoresTimeouts()
        {
            TwitchReturns(new BannedUser("1", "timedout", DateTime.UtcNow.AddMinutes(10)));

            await _sut.Register();

            await using var db = new ApplicationDbContext(_options);
            Assert.Empty(await db.BannedViewers.ToListAsync());
        }

        [Fact]
        public async Task Register_RemovesLiftedBansAndKeepsCurrentOnes()
        {
            await Seed(db =>
            {
                db.BannedViewers.AddRange(
                    new BannedViewer { UserId = "2", Username = "lifted" },
                    new BannedViewer { UserId = "3", Username = "before-rename" },
                    new BannedViewer { Username = "still" });
                db.ViewersTime.Add(new ViewerTime { Username = "lifted", UserId = "2", banned = true });
            });
            TwitchReturns(new BannedUser("3", "still", null));

            await _sut.Register();

            await using var db = new ApplicationDbContext(_options);
            var ban = await db.BannedViewers.SingleAsync();
            Assert.Equal(("3", "still"), (ban.UserId, ban.Username));
            Assert.False((await db.ViewersTime.SingleAsync()).banned);
        }

        [Fact]
        public async Task Register_WhenTwitchFails_ChangesNothing()
        {
            await Seed(db => db.BannedViewers.Add(new BannedViewer { Username = "still" }));
            _twitchService.GetAllBannedViewers().ThrowsAsync(new InvalidOperationException());

            await _sut.Register();

            await using var db = new ApplicationDbContext(_options);
            Assert.Single(await db.BannedViewers.ToListAsync());
        }

        [Fact]
        public async Task BanEvents_FollowTheUserIdNotTheName()
        {
            await Seed(db => db.ViewersTime.AddRange(
                new ViewerTime { Username = "newname", UserId = "1" },
                new ViewerTime { Username = "banned", UserId = "2" }));

            await RaiseBan(new BanEventArgs { UserId = "1", Name = "banned" });
            await using (var db = new ApplicationDbContext(_options))
            {
                Assert.Equal("1", (await db.BannedViewers.SingleAsync()).UserId);
                Assert.Equal(["1"], await db.ViewersTime.Where(x => x.banned).Select(x => x.UserId).ToListAsync());
            }

            await RaiseBan(new BanEventArgs { UserId = "1", Name = "banned", IsUnBan = true });
            await using (var db = new ApplicationDbContext(_options))
            {
                Assert.Empty(await db.BannedViewers.ToListAsync());
                Assert.False(await db.ViewersTime.AnyAsync(x => x.banned));
            }
        }

        [Fact]
        public async Task BanDuringSync_IsKept()
        {
            var twitchList = new TaskCompletionSource<List<BannedUser>>();
            _twitchService.GetAllBannedViewers().Returns(twitchList.Task);
            var sync = _sut.Register();
            // Raising the event blocks until the handler is done, and the handler waits for the sync.
            var ban = Task.Run(() => RaiseBan(new BanEventArgs { UserId = "5", Name = "justbanned" }));
            await Task.Delay(50);

            twitchList.SetResult([]);
            await Task.WhenAll(sync, ban).WaitAsync(TimeSpan.FromSeconds(10));

            await using var db = new ApplicationDbContext(_options);
            Assert.Equal("5", (await db.BannedViewers.SingleAsync()).UserId);
        }

        private async Task RaiseBan(BanEventArgs e)
        {
            _backbone.BanEvent += Raise.Event<AsyncEventHandler<BanEventArgs>>(this, e);
            await Task.CompletedTask;
        }

        private void TwitchReturns(params BannedUser[] users) =>
            _twitchService.GetAllBannedViewers().Returns(users.ToList());

        private async Task Seed(Action<ApplicationDbContext> seed)
        {
            await using var db = new ApplicationDbContext(_options);
            seed(db);
            await db.SaveChangesAsync();
        }

        public void Dispose()
        {
            _provider.Dispose();
            _connection.Dispose();
        }
    }
}
