using PenguinTwitchBot.Bot;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Wheel;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Extensions;
using PenguinTwitchBot.Database.Repository;
using Quartz.Core;
using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Commands.WheelSpin
{
    public class WheelService(
        IServiceBackbone serviceBackbone,
        ICommandHandler commandHandler,
        IDefaultCommandTriggerService defaultCommandTriggerService,
        IServiceScopeFactory scopeFactory,
        IWebSocketMessenger webSocketMessenger,
        Application.Notifications.IPenguinDispatcher dispatcher,
        IGameSettingsService gameSettingsService,
        ILogger<WheelService> logger,
        TimeProvider? timeProvider = null,
        Games.Records.IPrizeWinnerService? prizeWinners = null) :
        BaseCommandService(serviceBackbone, commandHandler, "WheelService", dispatcher), IHostedService, IWheelService
    {
        private readonly JsonSerializerOptions jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private int WinningIndex { get; set; }
        private Wheel? CurrentWheel { get; set; } = null;
        private readonly List<string> nameEntries = [];
        private readonly ConcurrentDictionary<string, string> nameEntryUserIds = new(StringComparer.OrdinalIgnoreCase);
        private Wheel? nameWheel = null;
        private bool nameWheelActive = false;
        private bool nameWheelShown = false;
        private readonly Lock spinResultLock = new();
        private bool awaitingSpinResult = false;
        private bool wheelVisible = false;
        private CancellationTokenSource? autoHideCancellation;
        private TimeSpan? autoHideDelay;
        private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

        public async Task OpenNameWheel()
        {
            var defaultCommand = await CommandHandler.GetDefaultCommandByDefaultCommandName("join");
            if(defaultCommand == null)
            {
                logger.LogError("Join command not found, cannot open name wheel");
                return;
            }
            
            nameWheelActive = true;
            nameEntries.Clear();
            nameEntryUserIds.Clear();
            nameWheel = null;
            await ServiceBackbone.SendChatMessage($"The viewer wheel is now open! Type !{defaultCommand.CustomCommandName} to enter the wheel.");
        }

        public async Task ShowNameWheel()
        {
            nameWheelShown = true;
            nameWheel = new()
            {
                WinningMessage = "Congratulations {label}!"
            };
            foreach (var name in nameEntries)
            {
                nameWheel.Properties.Add(new WheelProperty { Label = name });
            }
            await DisplayWheel(nameWheel);
        }

        public void CloseNameWheel()
        {
            nameWheelShown = false;
            nameWheelActive = false;
        }

        public async Task SpinNameWheel()
        {
            if (nameWheel == null) return;
            if (!wheelVisible) await DisplayWheel(nameWheel);
            await SpinWheel();
        }

        private static bool IsEligible(Wheel wheel, WheelProperty property) =>
            property.Enabled && !(wheel.RemoveWinners && property.Won);

        public async Task<bool> ShowWheel(Wheel wheel)
        {
            if (!wheel.Properties.Any(p => IsEligible(wheel, p)))
            {
                logger.LogWarning("Cannot show wheel: no eligible slices.");
                return false;
            }

            await DisplayWheel(wheel);
            return true;
        }

        private async Task DisplayWheel(Wheel wheel, bool cancelAutoHide = true)
        {
            if (cancelAutoHide) CancelAutoHide();
            var items = wheel.Properties.Where(p => IsEligible(wheel, p)).OrderBy(p => p.Order).ToList();
            lock (spinResultLock)
            {
                // The overlay reports the winner by position, so this must match the slices it draws.
                CurrentWheel = new Wheel
                {
                    Id = wheel.Id,
                    Name = wheel.Name,
                    WinningMessage = wheel.WinningMessage,
                    RemoveWinners = wheel.RemoveWinners,
                    Properties = items
                };
                awaitingSpinResult = false;
                wheelVisible = true;
            }

            var json = JsonSerializer.Serialize(new ShowWheel { Items = items }, jsonOptions);
            await QueueWheelMessageAsync(json, "show wheel");
        }

        public void HideWheel()
        {
            CancelAutoHide();
            _ = HideOverlay();
            nameWheel = null;
        }

        private Task HideOverlay(CancellationToken cancellationToken = default)
        {
            lock (spinResultLock)
            {
                if (cancellationToken.IsCancellationRequested) return Task.CompletedTask;
                awaitingSpinResult = false;
                wheelVisible = false;
            }
            return QueueWheelMessageAsync(JsonSerializer.Serialize(new HideWheel(), jsonOptions), "hide wheel");
        }

        private void CancelAutoHide()
        {
            Interlocked.Exchange(ref autoHideCancellation, null)?.Cancel();
        }

        private void StartAutoHide()
        {
            if (autoHideDelay is not { } delay) return;

            var cancellation = new CancellationTokenSource();
            lock (spinResultLock)
            {
                if (awaitingSpinResult || !wheelVisible) return;
                Interlocked.Exchange(ref autoHideCancellation, cancellation)?.Cancel();
            }
            _ = AutoHideAfter(delay, cancellation.Token);
        }

        private async Task AutoHideAfter(TimeSpan delay, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(delay, clock, cancellationToken);
                await HideOverlay(cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
        }

        public async Task<bool> SpinWheel()
        {
            var settings = await GetSettings();
            autoHideDelay = settings.AutoHide ? TimeSpan.FromSeconds(settings.AutoHideSeconds) : null;

            var wheel = CurrentWheel;
            if (wheel == null || !wheel.Properties.Any(p => IsEligible(wheel, p)))
            {
                logger.LogWarning("Cannot spin wheel: no eligible slices.");
                return false;
            }

            CancelAutoHide();

            if (!wheelVisible || wheel.Properties.Any(p => !IsEligible(wheel, p)))
            {
                await DisplayWheel(wheel);
            }

            int winningIndex;
            lock (spinResultLock)
            {
                var sample = RandomNumberGenerator.GetInt32(int.MaxValue) / (decimal)int.MaxValue;
                winningIndex = SelectWinningIndex(CurrentWheel!.Properties, sample);
                if (winningIndex < 0)
                {
                    logger.LogWarning("Cannot spin wheel: all entries have zero weight.");
                    awaitingSpinResult = false;
                    return false;
                }

                WinningIndex = winningIndex;
                awaitingSpinResult = true;
            }

            var spinWheel = new SpinWheel(winningIndex, (int)(settings.SpinSeconds * 1000), settings.SoundEnabled, settings.Volume);
            await QueueWheelMessageAsync(JsonSerializer.Serialize(spinWheel, jsonOptions), "spin wheel");
            return true;
        }

        public async Task<WheelSpinSettings> GetSettings()
        {
            var defaults = new WheelSpinSettings();
            return new WheelSpinSettings
            {
                SpinSeconds = await gameSettingsService.GetDoubleSetting(ModuleName, nameof(WheelSpinSettings.SpinSeconds), defaults.SpinSeconds),
                SoundEnabled = await gameSettingsService.GetBoolSetting(ModuleName, nameof(WheelSpinSettings.SoundEnabled), defaults.SoundEnabled),
                Volume = await gameSettingsService.GetDoubleSetting(ModuleName, nameof(WheelSpinSettings.Volume), defaults.Volume),
                AutoHide = await gameSettingsService.GetBoolSetting(ModuleName, nameof(WheelSpinSettings.AutoHide), defaults.AutoHide),
                AutoHideSeconds = await gameSettingsService.GetDoubleSetting(ModuleName, nameof(WheelSpinSettings.AutoHideSeconds), defaults.AutoHideSeconds)
            };
        }

        public async Task SaveSettings(WheelSpinSettings settings)
        {
            await gameSettingsService.SaveSetting(ModuleName, nameof(WheelSpinSettings.SpinSeconds), settings.SpinSeconds);
            await gameSettingsService.SaveSetting(ModuleName, nameof(WheelSpinSettings.SoundEnabled), settings.SoundEnabled);
            await gameSettingsService.SaveSetting(ModuleName, nameof(WheelSpinSettings.Volume), settings.Volume);
            await gameSettingsService.SaveSetting(ModuleName, nameof(WheelSpinSettings.AutoHide), settings.AutoHide);
            await gameSettingsService.SaveSetting(ModuleName, nameof(WheelSpinSettings.AutoHideSeconds), settings.AutoHideSeconds);
        }

        internal static string FormatWinningMessage(string? template, string winningLabel) =>
            (template ?? string.Empty)
                .Replace("{label}", winningLabel, StringComparison.OrdinalIgnoreCase)
                .Replace("{WheelSpinResult}", winningLabel, StringComparison.OrdinalIgnoreCase);

        public static int SelectWinningIndex(IReadOnlyList<WheelProperty> properties, decimal sample)
        {
            if (sample is < 0 or >= 1)
            {
                throw new ArgumentOutOfRangeException(nameof(sample));
            }

            decimal totalWeight = 0;
            for (var index = 0; index < properties.Count; index++)
            {
                if (!TryConvertWeight(properties[index].Weight, out var weight))
                {
                    continue;
                }

                totalWeight += weight;
            }

            if (totalWeight <= 0)
            {
                return -1;
            }

            var target = sample * totalWeight;
            decimal cumulative = 0;
            var lastEligibleIndex = -1;
            for (var index = 0; index < properties.Count; index++)
            {
                if (!TryConvertWeight(properties[index].Weight, out var weight))
                {
                    continue;
                }

                lastEligibleIndex = index;
                cumulative += weight;
                if (target < cumulative)
                {
                    return index;
                }
            }

            return lastEligibleIndex;
        }

        private static bool TryConvertWeight(float weight, out decimal result)
        {
            result = 0;
            if (!float.IsFinite(weight) || weight <= 0 || weight > 1e20f)
            {
                return false;
            }

            return decimal.TryParse(
                weight.ToString(CultureInfo.InvariantCulture),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out result) && result > 0;
        }

        private async Task QueueWheelMessageAsync(string json, string action)
        {
            try
            {
                await webSocketMessenger.AddToQueue(PenguinTwitchBot.Bot.Notifications.WsTopics.Wheel, json);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to {action} websocket message", action);
            }
        }

        public async Task<List<Wheel>> GetWheels()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var wheels = await db.Wheels.GetAsync(includeProperties: "Properties");
            foreach (var wheel in wheels)
            {
                wheel.Properties = [.. wheel.Properties.OrderBy(p => p.Order)];
            }
            return wheels;
        }

        public async Task AddWheel(Wheel wheel)
        {
            for (var i = 0; i < wheel.Properties.Count; i++)
            {
                wheel.Properties[i].Order = i;
            }
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await db.Wheels.AddAsync(wheel);
            await db.SaveChangesAsync();
        }

        public async Task SaveWheel(Wheel wheel)
        {
            for (var i = 0; i < wheel.Properties.Count; i++)
            {
                wheel.Properties[i].Order = i;
            }
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.Wheels.Update(wheel);
            await db.SaveChangesAsync();
        }

        public async Task DeleteProperties(List<WheelProperty> properties)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.WheelProperties.RemoveRange(properties);
            await db.SaveChangesAsync();
        }

        public async Task DeleteWheel(Wheel wheel)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.Wheels.Remove(wheel);
            await db.SaveChangesAsync();
        }

        public async Task ResetWinners(Guid wheelId)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            foreach (var property in await db.WheelProperties.GetAsync(p => p.WheelId == wheelId && p.Won))
            {
                property.Won = false;
                db.WheelProperties.Update(property);
            }
            await db.SaveChangesAsync();

            if (CurrentWheel?.Id != wheelId) return;
            var fullWheel = (await GetWheels()).FirstOrDefault(w => w.Id == wheelId);
            lock (spinResultLock)
            {
                if (CurrentWheel?.Id != wheelId) return;
                CurrentWheel.Properties.ForEach(p => p.Won = false);
                // A wheel on screen must keep matching the slices it drew until it is shown again.
                if (!wheelVisible && fullWheel != null) CurrentWheel = fullWheel;
            }
        }

        private async Task SaveWinner(WheelProperty winner)
        {
            if (winner.Id == Guid.Empty) return;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var property = (await db.WheelProperties.GetAsync(p => p.Id == winner.Id)).FirstOrDefault();
                if (property == null) return;
                property.Won = true;
                db.WheelProperties.Update(property);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to save the winning wheel slice");
            }
        }

        public async Task ValidateAndProcessWinner(int index)
        {
            Wheel wheel;
            WheelProperty winner;
            lock (spinResultLock)
            {
                // Idempotency: only the first valid stop event for a spin cycle is processed.
                if (!awaitingSpinResult || WinningIndex != index || CurrentWheel == null) return;
                awaitingSpinResult = false;
                wheel = CurrentWheel;
                winner = wheel.Properties[index];
                if (wheel.RemoveWinners) winner.Won = true;
            }

            if (wheel.RemoveWinners) await SaveWinner(winner);
            StartAutoHide();

            if (string.IsNullOrWhiteSpace(winner.Label)) return;

            var eventArgs = new CommandEventArgs
            {
                Command = "spinwheel",
                Arg = winner.Label,
                Args = [winner.Label],
                DisplayName = "System",
                Name = "system",
                IsBroadcaster = true,
                FromOwnChannel = true
            };

            await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                "spinwheel",
                DefaultCommandEventTypes.WheelSpinResult,
                eventArgs,
                new Dictionary<string, string>
                {
                    { "WheelSpinResult", winner.Label },
                    { "WinningLabel", winner.Label },
                    { "WinningMessage", FormatWinningMessage(wheel.WinningMessage, winner.Label) },
                    { "WheelName", wheel.Name ?? string.Empty },
                    { "WinningIndex", index.ToString() },
                    { "IsNameWheel", nameWheel != null ? "true" : "false" }
                });

            if (prizeWinners != null)
            {
                // Saved wheels have an id; the viewers' wheel doesn't.
                var isViewer = wheel.Id == Guid.Empty;
                await prizeWinners.RecordAsync(new()
                {
                    Game = Games.Records.PrizeGames.Wheel,
                    SourceName = isViewer ? "Viewers" : wheel.Name ?? string.Empty,
                    Label = winner.Label,
                    UserId = isViewer ? nameEntryUserIds.GetValueOrDefault(winner.Label) : null,
                    Username = isViewer ? winner.Label : null
                });
            }
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            switch (command.CommandProperties.CommandName)
            {
                case "showwheel":
                    { 
                        var wheel = await GetWheelFromCommand(e);
                        if (wheel == null) return CommandResult.Ok();
                        await ShowWheel(wheel);
                    }
                    break;
                case "hidewheel":
                    HideWheel();
                    break;
                case "spinwheel":
                    await SpinWheel();
                    break;
                case "join":
                    {
                        if (nameWheelActive && !ServiceBackbone.IsKnownBot(e.Name) && nameEntries.Contains(e.Name) == false)
                        {
                            nameEntries.Add(e.Name);
                            nameEntryUserIds[e.Name] = e.UserId;
                            if (nameWheel != null && nameWheelShown)
                            {
                                nameWheel.Properties.Add(new WheelProperty { Label = e.Name });
                                if (wheelVisible) await DisplayWheel(nameWheel, cancelAutoHide: false);
                            }
                        }
                    }
                    break;
                case "opennamewheel":
                    await OpenNameWheel();
                    break;
                case "shownamewheel":
                    await ShowNameWheel();
                    break;
                case "closenamewheel":
                    CloseNameWheel();
                    break;
                case "spinnamewheel":
                    await SpinNameWheel();
                    break;
            }
            return CommandResult.Ok();
        }

        private async Task<Wheel?> GetWheelFromCommand(CommandEventArgs e)
        {
            if(!Guid.TryParse(e.Arg, out var id))
            {
                logger.LogError("Invalid wheel id {id}", e.Arg);
                return null;
            }
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var wheels = await db.Wheels.GetAsync(includeProperties: "Properties");
            return wheels.FirstOrDefault(x => x.Id == id);
        }

        public override async Task Register()
        {
            await RegisterDefaultCommand("showwheel", this, ModuleName, Rank.Streamer);
            await RegisterDefaultCommand("hidewheel", this, ModuleName, Rank.Streamer);
            await RegisterDefaultCommand("spinwheel", this, ModuleName, Rank.Streamer);
            await RegisterDefaultCommand("join", this, ModuleName, Rank.Viewer);
            await RegisterDefaultCommand("opennamewheel", this, ModuleName, Rank.Streamer);
            await RegisterDefaultCommand("shownamewheel", this, ModuleName, Rank.Streamer);
            await RegisterDefaultCommand("closenamewheel", this, ModuleName, Rank.Streamer);
            await RegisterDefaultCommand("spinnamewheel", this, ModuleName, Rank.Streamer);
            logger.LogInformation("Registered commands for {moduleName}", ModuleName);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting {module}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopping {module}", ModuleName);
            HideWheel();
            return Task.CompletedTask;
        }
    }
}
