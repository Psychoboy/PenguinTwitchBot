using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public sealed record FishingChannelGoalSettings
    {
        public bool Enabled { get; init; }
        public string Name { get; init; } = "Community Catch Goal";
        public int Target { get; init; } = 100;
        public bool ResetEachStream { get; init; } = true;

        /// <summary>stop, repeat or raise.</summary>
        public string WhenReached { get; init; } = "stop";
        public int RaisePercent { get; init; } = 25;
        public bool StartFrenzy { get; init; } = true;
        public int FrenzyMinutes { get; init; } = 10;
        public double FrenzyMultiplier { get; init; } = 2;
        public bool AnnounceInChat { get; init; }

        public FishingChannelGoalSettings Normalize() => this with
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "Community Catch Goal" : Name.Trim().Length > 60 ? Name.Trim()[..60] : Name.Trim(),
            Target = Math.Clamp(Target, 1, 1_000_000),
            WhenReached = WhenReached is "repeat" or "raise" ? WhenReached : "stop",
            RaisePercent = Math.Clamp(RaisePercent, 1, 500),
            FrenzyMinutes = Math.Clamp(FrenzyMinutes, 1, 240),
            FrenzyMultiplier = double.IsFinite(FrenzyMultiplier) ? Math.Clamp(FrenzyMultiplier, 1, 10) : 2
        };
    }

    public sealed record FishingChannelGoalState
    {
        public DateTime StartedAtUtc { get; init; }
        public Guid? StreamId { get; init; }
        public int Target { get; init; }
        public bool Reached { get; init; }
        public int TimesReached { get; init; }

        // Waits here while another frenzy is running.
        public bool FrenzyOwed { get; init; }
    }

    public sealed record FishingChannelGoalStatus(bool Enabled, string Name, int Current, int Target, bool Reached, int TimesReached, bool FrenzyWaiting);

    public interface IFishingChannelGoalService
    {
        Task<FishingChannelGoalSettings> GetSettingsAsync();
        Task SaveSettingsAsync(FishingChannelGoalSettings settings);
        Task<FishingChannelGoalStatus> GetStatusAsync();
        Task ResetAsync();

        /// <summary>Checks the goal after a catch has been shown.</summary>
        Task OnCatchAsync(string userId, string username, string displayName);
    }

    /// <summary>A goal everyone's catches fill together. Progress is counted from the saved catches, so it survives a restart.</summary>
    public sealed class FishingChannelGoalService(
        IServiceScopeFactory scopeFactory,
        IGameSettingsService gameSettings,
        IChannelStreamService streams,
        IFishingFrenzyService frenzy,
        IDefaultCommandTriggerService triggers,
        IServiceBackbone serviceBackbone,
        IWebSocketMessenger messenger,
        ILogger<FishingChannelGoalService> logger,
        TimeProvider? timeProvider = null) : IFishingChannelGoalService, IHostedService, IDisposable
    {
        private const string GameName = "Fishing";
        private const string SettingsKey = "ChannelGoalSettingsJson";
        private const string StateKey = "ChannelGoalStateJson";
        private static readonly TimeSpan FrenzyCheck = TimeSpan.FromSeconds(10);

        private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private FishingChannelGoalSettings? _settings;
        private FishingChannelGoalState? _state;
        private ITimer? _timer;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _timer = _clock.CreateTimer(_ => _ = StartOwedFrenzyAsync(), null, FrenzyCheck, FrenzyCheck);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _timer?.Dispose();
            _timer = null;
            return Task.CompletedTask;
        }

        public async Task<FishingChannelGoalSettings> GetSettingsAsync() =>
            _settings ??= (await LoadAsync<FishingChannelGoalSettings>(SettingsKey) ?? new FishingChannelGoalSettings()).Normalize();

        public async Task SaveSettingsAsync(FishingChannelGoalSettings settings)
        {
            await _lock.WaitAsync();
            try
            {
                var previous = await GetSettingsAsync();
                var next = settings.Normalize();
                await StoreAsync(SettingsKey, next);
                _settings = next;
                var state = await GetStateAsync();
                if (!previous.Enabled && next.Enabled) await StoreStateAsync(await NewRunAsync(next.Target));
                else if (previous.Target != next.Target && state != null) await StoreStateAsync(state with { Target = next.Target, Reached = false });
                if (!next.Enabled && state?.FrenzyOwed == true) await StoreStateAsync(state with { FrenzyOwed = false });
            }
            finally { _lock.Release(); }
            await BroadcastAsync();
        }

        public async Task ResetAsync()
        {
            await _lock.WaitAsync();
            try
            {
                var settings = await GetSettingsAsync();
                await StoreStateAsync(await NewRunAsync(settings.Target));
            }
            finally { _lock.Release(); }
            await BroadcastAsync();
        }

        public async Task<FishingChannelGoalStatus> GetStatusAsync()
        {
            var settings = await GetSettingsAsync();
            if (!settings.Enabled) return new FishingChannelGoalStatus(false, settings.Name, 0, settings.Target, false, 0, false);
            await _lock.WaitAsync();
            try
            {
                var state = await EnsureRunAsync(settings);
                var current = state.Reached ? state.Target : Math.Min(await CountAsync(state), state.Target);
                return new FishingChannelGoalStatus(true, settings.Name, current, state.Target, state.Reached, state.TimesReached, state.FrenzyOwed);
            }
            finally { _lock.Release(); }
        }

        public async Task OnCatchAsync(string userId, string username, string displayName)
        {
            try
            {
                var settings = await GetSettingsAsync();
                if (!settings.Enabled) return;

                int reachedTarget = 0, timesReached = 0;
                await _lock.WaitAsync();
                try
                {
                    var state = await EnsureRunAsync(settings);
                    if (!state.Reached && await CountAsync(state) >= state.Target)
                    {
                        reachedTarget = state.Target;
                        timesReached = state.TimesReached + 1;
                        var owed = state.FrenzyOwed || settings.StartFrenzy;
                        var next = settings.WhenReached == "stop"
                            ? state with { Reached = true }
                            : await NewRunAsync(settings.WhenReached == "raise"
                                ? (int)Math.Min(1_000_000, Math.Ceiling(state.Target * (1 + settings.RaisePercent / 100.0)))
                                : state.Target);
                        await StoreStateAsync(next with { TimesReached = timesReached, FrenzyOwed = owed });
                    }
                }
                finally { _lock.Release(); }

                await BroadcastAsync(reachedTarget > 0);
                if (reachedTarget == 0) return;

                if (settings.AnnounceInChat)
                    await serviceBackbone.SendChatMessage($"🎣 {settings.Name} reached! Chat landed {reachedTarget:N0} fish, and {displayName} caught the last one!");
                await triggers.TriggerDefaultCommandEventAsync(FishingGoalService.CommandName, DefaultCommandEventTypes.FishingChannelGoalReached,
                    new CommandEventArgs { Command = FishingGoalService.CommandName, UserId = userId, Name = username, DisplayName = displayName },
                    new Dictionary<string, string>
                    {
                        ["Goal"] = settings.Name,
                        ["Target"] = reachedTarget.ToString(CultureInfo.InvariantCulture),
                        ["TimesReached"] = timesReached.ToString(CultureInfo.InvariantCulture),
                        ["User"] = username,
                        ["DisplayName"] = displayName,
                        ["UserId"] = userId
                    });
                await StartOwedFrenzyAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not update the channel fishing goal");
            }
        }

        internal async Task StartOwedFrenzyAsync()
        {
            try
            {
                var settings = await GetSettingsAsync();
                if (!settings.Enabled || (await GetStateAsync())?.FrenzyOwed != true || frenzy.GetActiveFrenzy() != null) return;
                await _lock.WaitAsync();
                try
                {
                    if (_state?.FrenzyOwed != true || frenzy.GetActiveFrenzy() != null) return;
                    // Still owed if this fails, so the next check tries again.
                    await frenzy.StartFrenzyAsync(settings.Name, settings.FrenzyMinutes, settings.FrenzyMultiplier, announceInChat: settings.AnnounceInChat);
                    await StoreStateAsync(_state with { FrenzyOwed = false });
                }
                finally { _lock.Release(); }
                await BroadcastAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not start the channel goal frenzy");
            }
        }

        private async Task<FishingChannelGoalState> EnsureRunAsync(FishingChannelGoalSettings settings)
        {
            var state = await GetStateAsync();
            var stream = await streams.GetCurrentAsync();
            if (state != null && (!settings.ResetEachStream || state.StreamId == stream?.Id)) return state;
            // Counts from the start of the stream, so the catch that got us here isn't missed.
            var run = await NewRunAsync(settings.Target);
            state = run with { StartedAtUtc = stream?.StartedAtUtc ?? run.StartedAtUtc, FrenzyOwed = state?.FrenzyOwed == true };
            await StoreStateAsync(state);
            return state;
        }

        private async Task<FishingChannelGoalState> NewRunAsync(int target) => new()
        {
            StartedAtUtc = _clock.GetUtcNow().UtcDateTime,
            StreamId = (await streams.GetCurrentAsync())?.Id,
            Target = target
        };

        private async Task<int> CountAsync(FishingChannelGoalState state)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.FishCatches.Find(x => x.CaughtAt >= state.StartedAtUtc).CountAsync();
        }

        private async Task<FishingChannelGoalState?> GetStateAsync() => _state ??= await LoadAsync<FishingChannelGoalState>(StateKey);

        private async Task StoreStateAsync(FishingChannelGoalState state)
        {
            await StoreAsync(StateKey, state);
            _state = state;
        }

        private Task StoreAsync<T>(string key, T value) => gameSettings.SetStringSetting(GameName, key, JsonSerializer.Serialize(value));

        private async Task<T?> LoadAsync<T>(string key) where T : class
        {
            var json = await gameSettings.GetStringSetting(GameName, key, string.Empty);
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<T>(json);
        }

        private async Task BroadcastAsync(bool justReached = false)
        {
            try
            {
                var status = await GetStatusAsync();
                await messenger.AddToQueue(WsTopics.Fishing, JsonSerializer.Serialize(new { channelGoal = status, justReached }, JsonSerializerOptions.Web));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not update the fishing goal overlay");
            }
        }

        public void Dispose()
        {
            _timer?.Dispose();
            _lock.Dispose();
        }
    }
}
