using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Test.Helpers;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public class FishingHabitsTests : IDisposable
    {
        private static readonly DateTime Monday = new(2026, 11, 2, 22, 0, 0, DateTimeKind.Utc);
        private readonly SqliteConnection _connection = SqliteTestDatabase.CreateConnection();
        private readonly ServiceProvider _serviceProvider;
        private readonly ApplicationDbContext _context;
        private readonly Dictionary<string, string> _stored = [];
        private readonly FishingHabitsService _sut;
        private readonly FishType _fish = new() { Id = Guid.CreateVersion7(), Name = "Minnow", BaseGold = 10, BaseWeight = 1, Enabled = true };

        public FishingHabitsTests()
        {
            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
            _serviceProvider = services.BuildServiceProvider();
            _context = _serviceProvider.GetRequiredService<ApplicationDbContext>();
            _context.FishTypes.Add(_fish);
            _context.SaveChanges();

            var gameSettings = Substitute.For<IGameSettingsService>();
            gameSettings.GetStringSetting("Fishing", Arg.Any<string>(), Arg.Any<string>())
                .Returns(x => _stored.GetValueOrDefault(x.ArgAt<string>(1), x.ArgAt<string>(2)));
            gameSettings.SetStringSetting("Fishing", Arg.Any<string>(), Arg.Any<string>())
                .Returns(Task.CompletedTask)
                .AndDoes(x => _stored[x.ArgAt<string>(1)] = x.ArgAt<string>(2));
            _sut = new FishingHabitsService(_serviceProvider.GetRequiredService<IServiceScopeFactory>(), gameSettings);
        }

        public void Dispose()
        {
            _context.Dispose();
            _serviceProvider.Dispose();
            _connection.Dispose();
        }

        private static IEnumerable<(string, DateTime)> Casts(string user, DateTime start, int count) =>
            Enumerable.Range(0, count).Select(x => (user, start.AddMinutes(x * 5)));

        private async Task AddCatches(int streams, int daysAgo)
        {
            var start = DateTime.UtcNow.AddDays(-daysAgo);
            for (var stream = 0; stream < streams; stream++)
            {
                _context.FishCatches.AddRange(Casts("1", start.AddDays(stream), 5)
                    .Select(x => new FishCatch { UserId = x.Item1, FishTypeId = _fish.Id, CaughtAt = x.Item2 }));
            }

            await _context.SaveChangesAsync();
        }

        [Fact]
        public void Calculate_CountsAStreamPastMidnightOnce()
        {
            var habits = FishingHabits.Calculate(Casts("1", Monday, 48), [], Monday.AddDays(7))!;

            Assert.Equal(1, habits.Streams);
            Assert.Equal(1, habits.StreamsPerWeek, 2);
        }

        [Fact]
        public void Calculate_AccountsForMissedStreams()
        {
            var casts = Enumerable.Range(0, 8).SelectMany(day => Casts("always", Monday.AddDays(day * 7), 20))
                .Concat(Enumerable.Range(0, 2).SelectMany(day => Casts("sometimes", Monday.AddDays(day * 7), 20)))
                .Concat(Enumerable.Range(0, 4).SelectMany(day => Casts("half", Monday.AddDays(day * 7), 20)));

            var habits = FishingHabits.Calculate(casts, [], Monday.AddDays(56))!;

            Assert.Equal(["Casual", "Regular", "Heavy"], habits.Groups.Select(x => x.Group));
            Assert.Equal([25.0, 50.0, 100.0], habits.Groups.Select(x => x.AttendancePercent));
            Assert.All(habits.Groups, x => Assert.Equal(20, x.CastsPerStream));
            Assert.Equal([5.0, 10.0, 20.0], habits.Groups.Select(x => x.CastsPerWeek));
        }

        [Fact]
        public void Calculate_SuggestsBonusTimeOnlyWithEnoughRecordedCatches()
        {
            var casts = Casts("1", Monday, 5).ToList();

            Assert.Null(FishingHabits.Calculate(casts, Enumerable.Repeat(true, 199).ToList(), Monday)!.BonusTimePercent);
            Assert.Equal(25, FishingHabits.Calculate(casts, Enumerable.Range(0, 200).Select(x => x % 4 == 0).ToList(), Monday)!.BonusTimePercent);
        }

        [Fact]
        public async Task GetHabits_UsesSavedHabitsUntilThereIsEnoughNewHistory()
        {
            Assert.Equal(FishingHabitsSource.Default, (await _sut.GetHabits(90)).Source);

            await AddCatches(streams: 10, daysAgo: 60);
            await _sut.SaveHabitsBeforeReset();
            await _context.FishCatches.ExecuteDeleteAsync();
            await AddCatches(streams: 3, daysAgo: 20);

            var (habits, source) = await _sut.GetHabits(90);
            Assert.Equal(FishingHabitsSource.Saved, source);
            Assert.Equal(10, habits.Streams);

            await AddCatches(streams: 6, daysAgo: 10);
            Assert.Equal(FishingHabitsSource.Recent, (await _sut.GetHabits(90)).Source);
        }

        [Fact]
        public async Task SaveHabitsBeforeReset_KeepsTheFullerRecord()
        {
            await AddCatches(streams: 10, daysAgo: 60);
            await _sut.SaveHabits();
            await _context.FishCatches.ExecuteDeleteAsync();
            await AddCatches(streams: 2, daysAgo: 5);

            await _sut.SaveHabitsBeforeReset();

            Assert.Equal(10, (await _sut.GetSavedHabits())!.Streams);
        }

        [Fact]
        public async Task GetHabits_IgnoresCastsOlderThanTheChosenDays()
        {
            await AddCatches(streams: 10, daysAgo: 60);

            Assert.Equal(FishingHabitsSource.Default, (await _sut.GetHabits(30)).Source);
        }

        [Fact]
        public async Task PricingSettings_AreRememberedWithinLimits()
        {
            await _sut.SavePricingSettings(new FishingPricingSettings { TargetWeeks = 999, PlayerGroup = "heavy", HistoryDays = 1, BonusTimePercent = 150 });

            var saved = await _sut.GetPricingSettings();

            Assert.Equal(new FishingPricingSettings { TargetWeeks = 260, PlayerGroup = "Heavy", HistoryDays = 14, BonusTimePercent = 100 }, saved);
        }
    }
}
