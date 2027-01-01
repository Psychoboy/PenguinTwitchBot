using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Models.Commands;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Wheel;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Migrations.Sqlite;
using PenguinTwitchBot.Test.Helpers;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.WheelSpin
{
    public class WheelServiceTests
    {
        [Fact]
        public void SelectWinningIndex_SelectsExactCumulativeBoundaries()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "A", Weight = 1.0f },
                new() { Label = "B", Weight = 0.75f },
                new() { Label = "C", Weight = 0.35f },
                new() { Label = "D", Weight = 1.9f }
            ];
            // Total weight = 4.0m
            // A: [0, 1.0), B: [1.0, 1.75), C: [1.75, 2.10), D: [2.10, 4.0)

            Assert.Equal(0, WheelService.SelectWinningIndex(properties, 0m));
            Assert.Equal(0, WheelService.SelectWinningIndex(properties, 0.999999m / 4m));
            Assert.Equal(1, WheelService.SelectWinningIndex(properties, 1.0m / 4m));
            Assert.Equal(1, WheelService.SelectWinningIndex(properties, 1.749999m / 4m));
            Assert.Equal(2, WheelService.SelectWinningIndex(properties, 1.75m / 4m));
            Assert.Equal(2, WheelService.SelectWinningIndex(properties, 2.099999m / 4m));
            Assert.Equal(3, WheelService.SelectWinningIndex(properties, 2.10m / 4m));
            Assert.Equal(3, WheelService.SelectWinningIndex(properties, 0.999999999m));
        }

        [Fact]
        public void SelectWinningIndex_SupportsFineGrainedWeightsAccurately()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "Rare", Weight = 0.005f },
                new() { Label = "Common", Weight = 0.995f }
            ];

            Assert.Equal(0, WheelService.SelectWinningIndex(properties, 0.004999m));
            Assert.Equal(1, WheelService.SelectWinningIndex(properties, 0.005m));
        }

        [Fact]
        public void SelectWinningIndex_SkipsZeroNegativeAndNonFiniteWeights()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "Zero", Weight = 0f },
                new() { Label = "Negative", Weight = -5f },
                new() { Label = "NaN", Weight = float.NaN },
                new() { Label = "Inf", Weight = float.PositiveInfinity },
                new() { Label = "Valid", Weight = 2.5f }
            ];

            Assert.Equal(4, WheelService.SelectWinningIndex(properties, 0m));
            Assert.Equal(4, WheelService.SelectWinningIndex(properties, 0.5m));
            Assert.Equal(4, WheelService.SelectWinningIndex(properties, 0.999999m));
        }

        [Fact]
        public void SelectWinningIndex_ReturnsNegativeOneWhenNoEligibleEntries()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "Zero", Weight = 0f },
                new() { Label = "Negative", Weight = -1f }
            ];

            Assert.Equal(-1, WheelService.SelectWinningIndex(properties, 0.5m));
            Assert.Equal(-1, WheelService.SelectWinningIndex([], 0.5m));
        }

        [Theory]
        [InlineData(-0.01)]
        [InlineData(1.0)]
        [InlineData(1.5)]
        public void SelectWinningIndex_ThrowsWhenSampleOutOfRange(decimal sample)
        {
            List<WheelProperty> properties = [new() { Label = "A", Weight = 1f }];

            Assert.Throws<ArgumentOutOfRangeException>(() => WheelService.SelectWinningIndex(properties, sample));
        }

        [Fact]
        public void SelectWinningIndex_UniformSamplesMatchConfiguredWeights()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "A", Weight = 1.0f },
                new() { Label = "B", Weight = 0.35f },
                new() { Label = "C", Weight = 0.9f },
                new() { Label = "D", Weight = 0.75f }
            ];

            var counts = new int[properties.Count];
            const int samples = 3000;
            for (var i = 0; i < samples; i++)
            {
                var sample = (i + 0.5m) / samples;
                counts[WheelService.SelectWinningIndex(properties, sample)]++;
            }

            Assert.Equal(1000, counts[0]);
            Assert.Equal(350, counts[1]);
            Assert.Equal(900, counts[2]);
            Assert.Equal(750, counts[3]);
        }

        [Theory]
        [InlineData("You won {label}!", "You won Hat!")]
        [InlineData("You won {WheelSpinResult}!", "You won Hat!")]
        [InlineData(null, "")]
        public void FormatWinningMessage_FillsInTheWinningSlice(string? template, string expected)
        {
            Assert.Equal(expected, WheelService.FormatWinningMessage(template, "Hat"));
        }

        private sealed class Harness : IAsyncDisposable
        {
            private readonly SqliteConnection connection = SqliteTestDatabase.CreateMigratedConnection();
            private readonly ServiceProvider services;
            public List<JsonElement> Sent { get; } = [];
            public List<Dictionary<string, string>> Results { get; } = [];
            public FakeTimeProvider Clock { get; } = new();
            public IGameSettingsService Settings { get; } = Substitute.For<IGameSettingsService>();
            public WheelService Service { get; }

            public Harness()
            {
                services = new ServiceCollection()
                    .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection))
                    .AddScoped<IUnitOfWork, UnitOfWork>().BuildServiceProvider();
                Settings.GetDoubleSetting(default!, default!, default).ReturnsForAnyArgs(c => c.ArgAt<double>(2));
                Settings.GetBoolSetting(default!, default!, default).ReturnsForAnyArgs(c => c.ArgAt<bool>(2));
                var messenger = Substitute.For<IWebSocketMessenger>();
                messenger.WhenForAnyArgs(m => m.AddToQueue(default!, default!))
                    .Do(c => Sent.Add(JsonDocument.Parse(c.ArgAt<string>(1)).RootElement));
                var triggers = Substitute.For<IDefaultCommandTriggerService>();
                triggers.WhenForAnyArgs(t => t.TriggerDefaultCommandEventAsync(default!, default!, default!, default!))
                    .Do(c => Results.Add(c.ArgAt<Dictionary<string, string>>(3)));
                var commands = Substitute.For<ICommandHandler>();
                commands.GetDefaultCommandByDefaultCommandName("join").Returns(new DefaultCommand { CustomCommandName = "join" });
                commands.GetCommand("join").Returns(new Command(new DefaultCommand { CommandName = "join" }, null!));
                Service = new WheelService(Substitute.For<IServiceBackbone>(), commands, triggers,
                    services.GetRequiredService<IServiceScopeFactory>(), messenger, Substitute.For<IPenguinDispatcher>(),
                    Settings, NullLogger<WheelService>.Instance, Clock);
            }

            public string[] Kinds => [.. Sent.Select(m => m.GetProperty("wheel").GetString()!)];
            public string[] ShownLabels => [.. Sent.Last(m => m.GetProperty("wheel").GetString() == "show")
                .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("label").GetString()!)];

            public async Task<Wheel> SaveAsync(bool removeWinners, params WheelProperty[] slices)
            {
                await Service.AddWheel(new Wheel { Name = "Test", RemoveWinners = removeWinners, Properties = [.. slices] });
                return await LoadAsync();
            }

            public async Task<Wheel> LoadAsync() => Assert.Single(await Service.GetWheels());

            public async Task<string> SpinAndLandAsync()
            {
                Assert.True(await Service.SpinWheel());
                await Service.ValidateAndProcessWinner(Sent[^1].GetProperty("spinTo").GetInt32());
                return Results[^1]["WheelSpinResult"];
            }

            public void EnableAutoHide() => Settings.GetBoolSetting(Arg.Any<string>(), nameof(WheelSpinSettings.AutoHide), Arg.Any<bool>()).Returns(true);

            public async ValueTask DisposeAsync()
            {
                await services.DisposeAsync();
                await connection.DisposeAsync();
            }
        }

        [Fact]
        public async Task DisabledSlicesAreNotShownAndTheResultStillMatches()
        {
            await using var harness = new Harness();
            var wheel = await harness.SaveAsync(false, new() { Label = "Off", Enabled = false }, new() { Label = "On" });

            Assert.True(await harness.Service.ShowWheel(wheel));

            Assert.Equal(["On"], harness.ShownLabels);
            Assert.Equal("On", await harness.SpinAndLandAsync());
            var spin = harness.Sent[^1];
            Assert.Equal(10000, spin.GetProperty("durationMs").GetInt32());
            Assert.True(spin.GetProperty("soundEnabled").GetBoolean());
            Assert.Equal(1, spin.GetProperty("volume").GetDouble());
        }

        [Fact]
        public async Task WheelWithNoEligibleSlicesIsNotShownOrSpun()
        {
            await using var harness = new Harness();
            var wheel = await harness.SaveAsync(false, new WheelProperty { Label = "Off", Enabled = false });

            Assert.False(await harness.Service.ShowWheel(wheel));
            Assert.False(await harness.Service.SpinWheel());
            Assert.Empty(harness.Sent);
        }

        [Fact]
        public async Task RemovedWinnersLeaveOnTheNextSpinAndReturnAfterReset()
        {
            await using var harness = new Harness();
            var wheel = await harness.SaveAsync(true, new() { Label = "A" }, new() { Label = "B" });
            await harness.Service.ShowWheel(wheel);

            var first = await harness.SpinAndLandAsync();
            Assert.Equal(["show", "spin"], harness.Kinds);
            Assert.Equal(first, Assert.Single((await harness.LoadAsync()).Properties, p => p.Won).Label);

            var second = await harness.SpinAndLandAsync();
            Assert.Equal(["show", "spin", "show", "spin"], harness.Kinds);
            Assert.NotEqual(first, second);
            Assert.Equal([second], harness.ShownLabels);
            Assert.False(await harness.Service.SpinWheel());

            await harness.Service.ResetWinners(wheel.Id);
            Assert.True(await harness.Service.ShowWheel(await harness.LoadAsync()));
            Assert.Equal(["A", "B"], harness.ShownLabels);
        }

        [Fact]
        public async Task AutoHideRunsAfterTheResultAndTheNextSpinShowsTheWheelAgain()
        {
            await using var harness = new Harness();
            harness.EnableAutoHide();
            await harness.Service.ShowWheel(await harness.SaveAsync(false, new WheelProperty { Label = "A" }));
            await harness.SpinAndLandAsync();

            harness.Clock.Advance(TimeSpan.FromSeconds(4));
            Assert.Equal(["show", "spin"], harness.Kinds);
            harness.Clock.Advance(TimeSpan.FromSeconds(1));
            Assert.True(SpinWait.SpinUntil(() => harness.Sent.Count == 3, TimeSpan.FromSeconds(5)));
            Assert.Equal("hide", harness.Kinds[^1]);

            await harness.Service.SpinWheel();
            Assert.Equal(["show", "spin"], harness.Kinds[^2..]);
        }

        [Fact]
        public async Task RejectedSpinKeepsThePendingAutoHide()
        {
            await using var harness = new Harness();
            harness.EnableAutoHide();
            await harness.Service.ShowWheel(await harness.SaveAsync(true, new WheelProperty { Label = "A" }));
            await harness.SpinAndLandAsync();

            Assert.False(await harness.Service.SpinWheel());
            harness.Clock.Advance(TimeSpan.FromSeconds(5));

            Assert.True(SpinWait.SpinUntil(() => harness.Sent.Count == 3, TimeSpan.FromSeconds(5)));
            Assert.Equal("hide", harness.Kinds[^1]);
        }

        [Fact]
        public async Task ResettingAHiddenWheelRestoresEverySliceOnTheNextSpin()
        {
            await using var harness = new Harness();
            var wheel = await harness.SaveAsync(true, new() { Label = "A" }, new() { Label = "B" });
            await harness.Service.ShowWheel(wheel);
            await harness.SpinAndLandAsync();
            await harness.SpinAndLandAsync();
            harness.Service.HideWheel();

            await harness.Service.ResetWinners(wheel.Id);
            Assert.True(await harness.Service.SpinWheel());

            Assert.Equal(["A", "B"], harness.ShownLabels);
        }

        [Fact]
        public async Task SpinningAgainCancelsAutoHide()
        {
            await using var harness = new Harness();
            harness.EnableAutoHide();
            await harness.Service.ShowWheel(await harness.SaveAsync(false, new WheelProperty { Label = "A" }));
            await harness.SpinAndLandAsync();
            await harness.Service.SpinWheel();

            harness.Clock.Advance(TimeSpan.FromSeconds(30));
            await Task.Delay(50);

            Assert.DoesNotContain("hide", harness.Kinds);
        }

        [Fact]
        public async Task ViewerWheelShowsEmptyAndKeepsWinners()
        {
            await using var harness = new Harness();
            await harness.Service.OpenNameWheel();
            await harness.Service.ShowNameWheel();
            Assert.Empty(harness.ShownLabels);

            await harness.Service.OnCommand(null, new CommandEventArgs { Command = "join", Name = "viewer" });
            Assert.Equal(["viewer"], harness.ShownLabels);

            Assert.Equal("viewer", await harness.SpinAndLandAsync());
            Assert.Equal("viewer", await harness.SpinAndLandAsync());
            Assert.Equal("true", harness.Results[^1]["IsNameWheel"]);
        }

        [Fact]
        public void MigrationKeepsExistingSlicesEnabled()
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connection, o => o.MigrationsAssembly(typeof(SqliteDesignTimeDbContextFactory).Assembly.GetName().Name))
                .Options;
            using var context = new ApplicationDbContext(options);
            context.GetService<IMigrator>().Migrate("20261228132843_FishCatchLuckyCasts");
            var (wheelId, sliceId) = (Guid.CreateVersion7(), Guid.CreateVersion7());
            context.Database.ExecuteSql($"INSERT INTO Wheels (Id, Name, WinningMessage) VALUES ({wheelId}, 'Old', 'Won')");
            context.Database.ExecuteSql($"INSERT INTO WheelProperties (Id, Label, Value, Weight, \"Order\", WheelId) VALUES ({sliceId}, 'A', 0, 1, 0, {wheelId})");

            context.GetService<IMigrator>().Migrate();

            var wheel = context.Set<Wheel>().Include(w => w.Properties).Single();
            Assert.False(wheel.RemoveWinners);
            var slice = Assert.Single(wheel.Properties);
            Assert.True(slice.Enabled);
            Assert.False(slice.Won);
        }
    }
}
