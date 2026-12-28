using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Test.Helpers;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing
{
    public class FishingCheckupTests : IDisposable
    {
        private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        private readonly SqliteConnection _connection = SqliteTestDatabase.CreateConnection();
        private readonly ServiceProvider _serviceProvider;
        private readonly ApplicationDbContext _context;
        private readonly FishingSettings _settings = new() { LineSnapChance = 0, RodSnapChance = 0, RepairCostMultiplier = 0.25 };
        private readonly FishType _fish = new() { Id = Guid.CreateVersion7(), Name = "Minnow", BaseGold = 10, BaseWeight = 1, Enabled = true };
        private readonly FishingShopItem _starter = new() { Id = Guid.CreateVersion7(), Name = "My Own Rod", Cost = 100, EquipmentSlot = EquipmentSlot.Rod, Enabled = true };
        private readonly FishingShopItem _best = new() { Id = Guid.CreateVersion7(), Name = "My Best Rod", Cost = 5000, EquipmentSlot = EquipmentSlot.Rod, Enabled = true };
        private readonly FishingAnalyticsService _sut;

        public FishingCheckupTests()
        {
            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
            _serviceProvider = services.BuildServiceProvider();
            _context = _serviceProvider.GetRequiredService<ApplicationDbContext>();
            _context.FishTypes.Add(_fish);
            _context.FishingShopItems.AddRange(_starter, _best);
            _context.SaveChanges();

            var fishingService = Substitute.For<IFishingService>();
            fishingService.GetSettings().Returns(_settings);
            var habitsService = Substitute.For<IFishingHabitsService>();
            habitsService.GetPricingSettings().Returns(new FishingPricingSettings());
            habitsService.GetHabits(Arg.Any<int>()).Returns((FishingHabits.CreateDefault(DateTime.UtcNow), FishingHabitsSource.Default));
            _sut = new FishingAnalyticsService(
                _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                fishingService,
                habitsService);
        }

        public void Dispose()
        {
            _context.Dispose();
            _serviceProvider.Dispose();
            _connection.Dispose();
        }

        private void AddPlayer(string userId, int casts, int gold, params FishingShopItem[] gear)
        {
            for (var stream = 1; stream <= 2; stream++)
            {
                _context.FishCatches.AddRange(Enumerable.Range(0, casts).Select(x => new FishCatch
                {
                    UserId = userId,
                    FishTypeId = _fish.Id,
                    GoldEarned = 10,
                    Weight = 1,
                    CaughtAt = DateTime.UtcNow.AddDays(-7 * stream).AddMinutes(x)
                }));
            }

            _context.FishingGolds.Add(new FishingGold { UserId = userId, TotalGold = gold });
            _context.UserFishingBoosts.AddRange(gear.Select(x => new UserFishingBoost { UserId = userId, ShopItemId = x.Id }));
        }

        private static (string, Guid, double, int, DateTime) Catch(string user, Guid fish, double weight, int gold, double daysAgo) =>
            (user, fish, weight, gold, Now.AddDays(-daysAgo));

        [Fact]
        public async Task GetCheckup_WithoutHistory_HasNoAnswers()
        {
            var checkup = await _sut.GetCheckup();

            Assert.Equal("Unknown", checkup.Gold.Status);
            Assert.Equal("Unknown", checkup.Upgrades.Status);
            Assert.Equal("Unknown", checkup.Boards.Status);
        }

        [Fact]
        public async Task GetCheckup_CountsGoldPerStreamForEachGroup()
        {
            AddPlayer("casual", 5, 0);
            AddPlayer("regular", 10, 0);
            AddPlayer("heavy", 20, 0);
            _context.FishingRepairEvents.Add(new FishingRepairEvent { UserId = "heavy", GoldPaid = 100, RepairedAt = DateTime.UtcNow.AddDays(-1) });
            _context.FishingSnapEvents.Add(new FishingSnapEvent { UserId = "regular", TotalGoldLost = 40, SnappedAt = DateTime.UtcNow.AddDays(-7) });
            await _context.SaveChangesAsync();

            var groups = (await _sut.GetCheckup()).GoldByGroup;

            Assert.Equal(new FishingGroupGold("Casual", 1, 50, 0, 0, 50), groups[0]);
            Assert.Equal(new FishingGroupGold("Regular", 1, 100, 0, 20, 80), groups[1]);
            Assert.Equal(new FishingGroupGold("Heavy", 1, 200, 50, 0, 150), groups[2]);
        }

        [Fact]
        public async Task GetCheckup_CountsLuckyCastsOnlyWhereTheyWereRecorded()
        {
            AddPlayer("1", 10, 0);
            FishCatch Recorded(bool extra, Guid? eaten = null) => new() { UserId = "1", FishTypeId = _fish.Id, CaughtAt = DateTime.UtcNow.AddDays(-1), IsExtraCatch = extra, EatenFishTypeId = eaten };
            _context.FishCatches.AddRange(Recorded(false), Recorded(false, Guid.CreateVersion7()), Recorded(false), Recorded(true));
            await _context.SaveChangesAsync();

            Assert.Equal(new FishingLuckyCasts(3, 1, 1, 0.01, 0.01), (await _sut.GetCheckup()).LuckyCasts);
        }

        [Fact]
        public async Task GetCheckup_WithRepairsOff_CountsWornOutGear()
        {
            _settings.RepairCostMultiplier = 0;
            _starter.MaxDurability = 10;
            _starter.DurabilityLossPerUse = 1;
            AddPlayer("1", 10, 0, _starter);
            await _context.SaveChangesAsync();

            Assert.All((await _sut.GetCheckup()).GoldByGroup, x => Assert.Equal(100, x.RepairsPerStream));
        }

        [Fact]
        public async Task GetCheckup_FindsTheNextUpgradeInTheRealShop()
        {
            AddPlayer("casual", 5, 100);
            AddPlayer("regular", 10, 0, _starter);
            AddPlayer("heavy", 20, 0, _starter, _best);
            await _context.SaveChangesAsync();

            var groups = (await _sut.GetCheckup()).UpgradesByGroup;

            Assert.Equal(1, groups[0].CanBuyNow);
            Assert.Equal(1, groups[1].Saving);
            Assert.InRange(groups[1].WeeksToNext!.Value, 50, 55);
            Assert.Equal(1, groups[2].OwnsEverything);
        }

        [Theory]
        [InlineData(100, 10, 5, "Good", null)]
        [InlineData(100, 80, 5, "Watch", "Repair Cost Multiplier")]
        [InlineData(100, 20, 90, "Problem", "reel jam")]
        public void EvaluateGold_SuggestsTheBiggestCost(double earned, double repairs, double accidents, string status, string? suggestion)
        {
            var answer = FishingAnalyticsService.EvaluateGold(
                [new("Regular", 5, earned, repairs, accidents, earned - repairs - accidents)], _settings, "Reel");

            Assert.Equal(status, answer.Status);
            if (suggestion == null) Assert.Null(answer.Suggestion);
            else Assert.Contains(suggestion, answer.Suggestion);
        }

        [Theory]
        [InlineData(0, 10, 0, 0, 3.0, "Good")]
        [InlineData(0, 10, 0, 0, 12.0, "Problem")]
        [InlineData(8, 2, 0, 0, 3.0, "Watch")]
        [InlineData(0, 2, 0, 8, 3.0, "Watch")]
        [InlineData(0, 2, 8, 0, 3.0, "Problem")]
        public void EvaluateUpgrades_UsesTheTargetWeeks(int canBuy, int saving, int cannotEarn, int ownsAll, double weeks, string status)
        {
            var answer = FishingAnalyticsService.EvaluateUpgrades(
                [new("Regular", 10, canBuy, saving, cannotEarn, ownsAll, weeks)], 5, new FishingPricingSettings { TargetWeeks = 26 });

            Assert.Equal(status, answer.Status);
        }

        [Fact]
        public void Boards_CountChangesButNotTheFirstEntries()
        {
            var fish = Guid.NewGuid();
            var weeks = FishingBoardActivity.Calculate(
            [
                Catch("a", fish, 1, 50, 20), Catch("b", fish, 0.5, 10, 20),
                Catch("b", fish, 2, 100, 3), Catch("b", fish, 1.5, 100, 2)
            ], Now);

            Assert.Equal(2, weeks.Count);
            Assert.Equal((1, 0, 1), (weeks[0].WeightRecords, weeks[0].ValuableCatches, weeks[0].GoldMoves));
            Assert.Equal(0, weeks[1].Total);
        }

        [Fact]
        public void Boards_CountNewValuableCatchesOnceTheBoardIsFull()
        {
            var fish = Guid.NewGuid();
            var catches = Enumerable.Range(0, 10).Select(x => Catch("a", fish, 1, 10 + x, 10))
                .Append(Catch("a", fish, 1, 10, 1))
                .Append(Catch("a", fish, 1, 11, 1));

            Assert.Equal(1, FishingBoardActivity.Calculate(catches, Now)[0].ValuableCatches);
        }

        [Theory]
        [InlineData(new[] { 3 }, "Unknown")]
        [InlineData(new[] { 0, 0, 0, 0, 9, 9, 9, 9 }, "Problem")]
        [InlineData(new[] { 1, 1, 1, 1, 9, 9, 9, 9 }, "Watch")]
        [InlineData(new[] { 8, 8, 8, 8, 40, 40, 40, 40 }, "Good")]
        [InlineData(new[] { 3, 3 }, "Good")]
        public void Boards_AreJudgedOnRecentWeeks(int[] changes, string status)
        {
            var weeks = changes.Select(x => new FishingBoardWeek(Now, x, 0, 0)).ToList();

            Assert.Equal(status, FishingBoardActivity.Evaluate(weeks).Status);
        }
    }
}
