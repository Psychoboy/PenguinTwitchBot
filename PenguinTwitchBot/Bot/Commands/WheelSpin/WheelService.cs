using PenguinTwitchBot.Bot;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Wheel;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Extensions;
using PenguinTwitchBot.Database.Repository;
using Quartz.Core;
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
        ILogger<WheelService> logger) : 
        BaseCommandService(serviceBackbone, commandHandler, "WheelService", dispatcher), IHostedService, IWheelService
    {
        private readonly JsonSerializerOptions jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private int WinningIndex { get; set; }
        private Wheel? CurrentWheel { get; set; } = null;
        private readonly List<string> nameEntries = [];
        private Wheel? nameWheel = null;
        private bool nameWheelActive = false;
        private bool nameWheelShown = false;
        private readonly Lock spinResultLock = new();
        private bool awaitingSpinResult = false;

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
            nameWheel = null;
            await ServiceBackbone.SendChatMessage($"The viewer wheel is now open! Type !{defaultCommand.CustomCommandName} to enter the wheel.");
        }

        public void ShowNameWheel()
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
            ShowWheel(nameWheel);
        }

        public void CloseNameWheel()
        {
            nameWheelShown = false;
            nameWheelActive = false;
        }

        public void SpinNameWheel()
        {
            if(nameWheel == null) return;
            SpinWheel();
        }

        public void ShowWheel(Wheel wheel)
        {
            var showWheel = new ShowWheel();
            var props = wheel.Properties;
            props.Sort((a, b) => a.Order.CompareTo(b.Order));
            wheel.Properties = props;
            CurrentWheel = wheel;

            showWheel.Items.AddRange(props);
            var json = JsonSerializer.Serialize(showWheel, jsonOptions);
            _ = QueueWheelMessageAsync(json, "show wheel");
        }

        public void HideWheel()
        {
            var hideWheel = new HideWheel();
            var json = JsonSerializer.Serialize(hideWheel, jsonOptions);
            lock (spinResultLock)
            {
                awaitingSpinResult = false;
            }
            _ = QueueWheelMessageAsync(json, "hide wheel");
            nameWheel = null;
        }

        public void SpinWheel()
        {
            int winningIndex;
            lock (spinResultLock)
            {
                var props = CurrentWheel?.Properties;
                if (props == null || props.Count == 0)
                {
                    logger.LogWarning("Cannot spin wheel: no properties configured.");
                    awaitingSpinResult = false;
                    return;
                }

                var sample = RandomNumberGenerator.GetInt32(int.MaxValue) / (decimal)int.MaxValue;
                winningIndex = SelectWinningIndex(props, sample);
                if (winningIndex < 0)
                {
                    logger.LogWarning("Cannot spin wheel: all entries have zero weight.");
                    awaitingSpinResult = false;
                    return;
                }

                WinningIndex = winningIndex;
                awaitingSpinResult = true;
            }

            var spinWheel = new SpinWheel(winningIndex);
            var json = JsonSerializer.Serialize(spinWheel, jsonOptions);
            _ = QueueWheelMessageAsync(json, "spin wheel");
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
        public async Task ValidateAndProcessWinner(int index)
        {
            var shouldProcess = false;
            lock (spinResultLock)
            {
                // Idempotency: only the first valid stop event for a spin cycle is processed.
                if (awaitingSpinResult && WinningIndex == index)
                {
                    awaitingSpinResult = false;
                    shouldProcess = true;
                }
            }

            if (shouldProcess)
            {
                var winningLabel = CurrentWheel?.Properties[index].Label;
                if (!string.IsNullOrWhiteSpace(winningLabel))
                {
                    var winningMessage = FormatWinningMessage(CurrentWheel?.WinningMessage, winningLabel);

                    var eventArgs = new CommandEventArgs
                    {
                        Command = "spinwheel",
                        Arg = winningLabel,
                        Args = [winningLabel],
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
                            { "WheelSpinResult", winningLabel },
                            { "WinningLabel", winningLabel },
                            { "WinningMessage", winningMessage },
                            { "WheelName", CurrentWheel?.Name ?? string.Empty },
                            { "WinningIndex", index.ToString() },
                            {"IsNameWheel", nameWheel != null ? "true" : "false" }
                        });
                }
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
                        ShowWheel(wheel);
                    }
                    break;
                case "hidewheel":
                    HideWheel();
                    break;
                case "spinwheel":
                    {
                        if(CurrentWheel != null)
                            SpinWheel();
                    }
                    break;
                case "join":
                    {
                        if (nameWheelActive && !ServiceBackbone.IsKnownBot(e.Name) && nameEntries.Contains(e.Name) == false)
                        {
                            nameEntries.Add(e.Name);
                            if (nameWheel != null && nameWheelShown)
                            {
                                nameWheel.Properties.Add(new WheelProperty { Label = e.Name });
                                ShowWheel(nameWheel);
                            }
                        }
                    }
                    break;
                case "opennamewheel":
                    await OpenNameWheel();
                    break;
                case "shownamewheel":
                    ShowNameWheel();
                    break;
                case "closenamewheel":
                    CloseNameWheel();
                    break;
                case "spinnamewheel":
                    SpinNameWheel();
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
