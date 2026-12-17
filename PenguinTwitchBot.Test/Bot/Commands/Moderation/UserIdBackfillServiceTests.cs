using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Giveaway;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Test.Helpers;
using PenguinTwitchBot.TwitchApi.Models.Users;

namespace PenguinTwitchBot.Test.Bot.Commands.Moderation
{
    public sealed class UserIdBackfillServiceTests : IDisposable
    {
        private readonly SqliteConnection _connection = SqliteTestDatabase.CreateConnection();
        private readonly DbContextOptions<ApplicationDbContext> _options;
        private readonly ServiceProvider _provider;
        private readonly ITwitchService _twitch = Substitute.For<ITwitchService>();
        private readonly UserIdBackfillService _sut;

        public UserIdBackfillServiceTests()
        {
            _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
            using (var db = new ApplicationDbContext(_options)) db.Database.EnsureCreated();
            _provider = new ServiceCollection()
                .AddScoped<IUnitOfWork>(_ => new UnitOfWork(new ApplicationDbContext(_options)))
                .BuildServiceProvider();
            _sut = new UserIdBackfillService(
                _provider.GetRequiredService<IServiceScopeFactory>(), _twitch, NullLogger<UserIdBackfillService>.Instance);
        }

        [Fact]
        public async Task Viewers_MatchesKnownNamesAndLeavesUnknownAndAmbiguousOnes()
        {
            await Seed(db =>
            {
                db.Viewers.AddRange(Viewer("1", "known"), Viewer("2", "shared"), Viewer("3", "shared"));
                db.GiveawayExclusions.AddRange(Exclusion("@Known"), Exclusion("shared"), Exclusion("gone"));
                db.GiveawayWinners.Add(new GiveawayWinner { Username = "KNOWN" });
                db.UserRegisteredVoices.Add(new UserRegisteredVoice { Username = "known", Name = "v" });
            });

            await _sut.MatchFromViewersAsync(default);

            await using var db = new ApplicationDbContext(_options);
            var exclusions = await db.GiveawayExclusions.ToDictionaryAsync(x => x.Username, x => x.UserId);
            Assert.Equal("1", exclusions["@Known"]);
            Assert.Equal("", exclusions["shared"]);
            Assert.Equal("", exclusions["gone"]);
            Assert.Equal("1", (await db.GiveawayWinners.SingleAsync()).UserId);
            Assert.Equal("1", (await db.UserRegisteredVoices.SingleAsync()).UserId);
        }

        [Fact]
        public async Task Viewers_MergesEntriesSavedByNameWithoutLosingTickets()
        {
            await Seed(db =>
            {
                db.Viewers.Add(Viewer("1", "known"));
                db.GiveawayEntries.AddRange(
                    new GiveawayEntry { Username = "known", Tickets = 3 },
                    new GiveawayEntry { UserId = "1", Username = "oldname", Tickets = 4 });
            });

            await _sut.MatchFromViewersAsync(default);

            await using var db = new ApplicationDbContext(_options);
            var entry = await db.GiveawayEntries.SingleAsync();
            Assert.Equal(("1", 7), (entry.UserId, entry.Tickets));
        }

        [Fact]
        public async Task Twitch_MatchesExclusionsButNeverWinners()
        {
            await Seed(db =>
            {
                db.GiveawayExclusions.AddRange(Exclusion("Lurker"), Exclusion("not a login"));
                db.GiveawayWinners.Add(new GiveawayWinner { Username = "lurker" });
                db.GiveawayEntries.Add(new GiveawayEntry { Username = "lurker", Tickets = 2 });
            });
            _twitch.GetUsers(Arg.Is<List<string>>(x => x.Count == 1 && x[0] == "lurker")).Returns([new User("9", "lurker", "Lurker", "", DateTime.UtcNow)]);

            Assert.True(await _sut.MatchFromTwitchAsync(default));

            await using var db = new ApplicationDbContext(_options);
            var exclusions = await db.GiveawayExclusions.ToDictionaryAsync(x => x.Username, x => x.UserId);
            Assert.Equal("9", exclusions["Lurker"]);
            Assert.Equal("", exclusions["not a login"]);
            Assert.Equal("9", (await db.GiveawayEntries.SingleAsync()).UserId);
            Assert.Equal("", (await db.GiveawayWinners.SingleAsync()).UserId);
        }

        [Fact]
        public async Task Twitch_AsksForARetryWhenTheLookupFails()
        {
            await Seed(db => db.GiveawayExclusions.Add(Exclusion("lurker")));
            _twitch.GetUsers(default!).ReturnsForAnyArgs((List<User?>?)null);

            Assert.False(await _sut.MatchFromTwitchAsync(default));
        }

        private static Viewer Viewer(string id, string login) => new() { UserId = id, Username = login, DisplayName = login };
        private static GiveawayExclusion Exclusion(string name) => new() { Username = name };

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
