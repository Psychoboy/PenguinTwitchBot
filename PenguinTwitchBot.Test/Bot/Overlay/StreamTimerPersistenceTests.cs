using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Hubs;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Test.Helpers;

namespace PenguinTwitchBot.Test.Bot.Overlay
{
    public class StreamTimerPersistenceTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _provider;
        private readonly IActionManagementService _actions = Substitute.For<IActionManagementService>();

        public StreamTimerPersistenceTests()
        {
            _connection = SqliteTestDatabase.CreateConnection();

            var services = new ServiceCollection();
            services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection), ServiceLifetime.Scoped);
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            _actions.GetActionsByTriggerTypeAndNameEnabledAsync(default, default!).ReturnsForAnyArgs([]);
            services.AddSingleton(_actions);
            services.AddSingleton(Substitute.For<IAction>());
            _provider = services.BuildServiceProvider();
        }

        public void Dispose()
        {
            _provider.Dispose();
            _connection.Close();
            _connection.Dispose();
            GC.SuppressFinalize(this);
        }

        private StreamTimerService CreateService()
        {
            return new StreamTimerService(
                Substitute.For<IHubContext<MainHub>>(),
                _provider.GetRequiredService<IServiceScopeFactory>(),
                Substitute.For<ILogger<StreamTimerService>>());
        }

        [Fact]
        public async Task SetTime_PersistsAcrossRestart()
        {
            var original = CreateService();
            await original.StartAsync(CancellationToken.None);
            await original.ConfigureAsync("down", 420);
            await original.StopAsync(CancellationToken.None);

            var restarted = CreateService();
            await restarted.StartAsync(CancellationToken.None);

            var state = restarted.GetState();
            Assert.Equal(420, state.Seconds, 1);
            Assert.Equal("down", state.Direction);

            await restarted.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task RunningTimer_IsRestoredStopped()
        {
            var original = CreateService();
            await original.StartAsync(CancellationToken.None);
            await original.StartAsync("up", 60);

            // Restore while the original is still running, mimicking a crash rather than a clean shutdown.
            var restarted = CreateService();
            await restarted.StartAsync(CancellationToken.None);

            Assert.True(original.GetState().IsRunning);
            Assert.False(restarted.GetState().IsRunning);
            Assert.Equal(60, restarted.GetState().Seconds, 0);

            await original.StopAsync(CancellationToken.None);
            await restarted.StopAsync(CancellationToken.None);
        }

        private Task AssertZeroTriggerLookups(int count) =>
            _actions.Received(count).GetActionsByTriggerTypeAndNameEnabledAsync(TriggerTypes.StreamTimerZero, "StreamTimer.Zero.Default");

        [Fact]
        public async Task CountDownTo_ResumesAfterRestart_AndFiresOnceAtTheTarget()
        {
            var original = CreateService();
            await original.StartAsync(CancellationToken.None);
            var target = DateTime.UtcNow.AddSeconds(2);
            await original.CountDownToAsync("Default", target);
            await original.StopAsync(CancellationToken.None);

            var restarted = CreateService();
            await restarted.StartAsync(CancellationToken.None);

            Assert.True(restarted.GetState().IsRunning);
            Assert.Equal(target, restarted.GetState().TargetUtc);
            await AssertZeroTriggerLookups(0);

            await Task.Delay(3000);
            await restarted.StopAsync(CancellationToken.None);

            await AssertZeroTriggerLookups(1);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task CountDownTo_MissedWhileBotWasOff_NeverFiresLate(bool stoppedBeforeShutdown)
        {
            var original = CreateService();
            await original.StartAsync(CancellationToken.None);
            await original.CountDownToAsync("Default", DateTime.UtcNow.AddMilliseconds(500));
            if (stoppedBeforeShutdown) await original.StopAsync(reset: false);
            await original.StopAsync(CancellationToken.None);
            _actions.ClearReceivedCalls();
            await Task.Delay(700);

            var restarted = CreateService();
            await restarted.StartAsync(CancellationToken.None);
            await Task.Delay(600);

            Assert.False(restarted.GetState().IsRunning);
            Assert.Equal(0, restarted.GetCurrentSeconds());
            await AssertZeroTriggerLookups(0);

            await restarted.StartAsync("down");
            await Task.Delay(600);

            Assert.Equal(0, restarted.GetCurrentSeconds());
            await AssertZeroTriggerLookups(0);

            await restarted.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task CountDownTo_StartedAgainAfterTheTargetPassed_DoesNotFireLate()
        {
            var service = CreateService();
            await service.StartAsync(CancellationToken.None);
            await service.CountDownToAsync("Default", DateTime.UtcNow.AddMilliseconds(700));
            await service.StopAsync(reset: false);
            await Task.Delay(900);

            await service.StartAsync("down");
            await Task.Delay(600);

            await AssertZeroTriggerLookups(0);
            await service.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task AddTime_PersistsAcrossRestart()
        {
            var original = CreateService();
            await original.StartAsync(CancellationToken.None);
            await original.SetTimeAsync(100);
            await original.AddTimeAsync(50);
            await original.StopAsync(CancellationToken.None);

            var restarted = CreateService();
            await restarted.StartAsync(CancellationToken.None);

            Assert.Equal(150, restarted.GetState().Seconds, 1);

            await restarted.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task Restore_WithNoSavedState_LeavesTimerAtZeroAndStopped()
        {
            var service = CreateService();
            await service.StartAsync(CancellationToken.None);

            var state = service.GetState();
            Assert.False(state.IsRunning);
            Assert.Equal(0, state.Seconds);

            await service.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task Persist_WritesASingleSettingRow()
        {
            var service = CreateService();
            await service.StartAsync(CancellationToken.None);

            await service.SetTimeAsync(30);
            await service.AddTimeAsync(15);
            await service.ConfigureAsync("down", 90);
            await service.StopAsync(CancellationToken.None);

            using var scope = _provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var rows = await context.Settings.Where(s => s.Name == "StreamTimerState").ToListAsync();

            Assert.Single(rows);
        }

        [Fact]
        public async Task MultipleTimers_PersistAndRestoreAcrossRestart()
        {
            var original = CreateService();
            await original.StartAsync(CancellationToken.None);

            await original.ConfigureAsync("down", 123);
            await original.CreateTimerAsync("Subathon");
            await original.ConfigureTimerAsync("Subathon", "up", 456);

            await original.StopAsync(CancellationToken.None);

            var restarted = CreateService();
            await restarted.StartAsync(CancellationToken.None);

            var defaultState = restarted.GetState("Default");
            var subathonState = restarted.GetState("Subathon");

            Assert.Equal("Default", defaultState.Name);
            Assert.Equal("down", defaultState.Direction);
            Assert.Equal(123, defaultState.Seconds, 1);

            Assert.Equal("Subathon", subathonState.Name);
            Assert.Equal("up", subathonState.Direction);
            Assert.Equal(456, subathonState.Seconds, 1);

            await restarted.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task LegacySetting_RestoredIntoDefaultTimer()
        {
            // Seed a legacy setting row
            using (var scope = _provider.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                context.Settings.Add(new global::PenguinTwitchBot.Database.Bot.Models.Setting
                {
                    Name = "StreamTimerState",
                    DataType = global::PenguinTwitchBot.Database.Bot.Models.Setting.DataTypeEnum.String,
                    StringSetting = System.Text.Json.JsonSerializer.Serialize(new { Direction = "down", Seconds = 999.0 })
                });
                await context.SaveChangesAsync();
            }

            var service = CreateService();
            await service.StartAsync(CancellationToken.None);

            var state = service.GetState();
            Assert.Equal("Default", state.Name);
            Assert.Equal("down", state.Direction);
            Assert.Equal(999.0, state.Seconds, 1);

            await service.StopAsync(CancellationToken.None);
        }
    }
}
