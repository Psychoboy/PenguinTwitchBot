using PenguinTwitchBot.Application.Alert.Notification;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Alerts;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Repository;
using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Bot.Commands.AudioCommand
{
    public class AudioCommands(
        Application.Notifications.IPenguinDispatcher dispatcher,
        IServiceScopeFactory scopeFactory,
        ILogger<AudioCommands> logger,
        IServiceBackbone eventService,
        ILanguage language,
        ICommandHandler commandHandler,
        ICommandCostService commandCostService,
        Analytics.IUsageTracker? usageTracker = null) : BaseCommandService(eventService, commandHandler, "AudioHooks", dispatcher), IHostedService
    {
        readonly ConcurrentDictionary<string, PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand> Commands = [];

        private async Task LoadAudioCommands()
        {
            logger.LogInformation("Loading Audio Hooks");
            var count = 0;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                Commands.Clear(); //Make sure we don't double up
                var commands = await db.AudioCommands.GetAllAsync();
                foreach (var command in commands)
                {
                    Commands[command.CommandName] = command;
                    count++;
                }
            }
            logger.LogInformation("Finished loading Audio Hooks: {count}", count);
        }

        public async Task AddAudioCommand(PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand audioCommand)
        {
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                if (await db.AudioCommands.Find(x => x.CommandName.Equals(audioCommand.CommandName)).FirstOrDefaultAsync() != null)
                {
                    logger.LogWarning("Audio command already exists");
                    return;
                }
                await db.AudioCommands.AddAsync(audioCommand);
                Commands[audioCommand.CommandName] = audioCommand;
                await db.SaveChangesAsync();
            }
            await LoadAudioCommands();
        }

        public async Task SaveAudioCommand(PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand audioCommand)
        {
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                db.AudioCommands.Update(audioCommand);
                await db.SaveChangesAsync();
            }
            await LoadAudioCommands();
        }

        public async Task DeleteAudioCommand(PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand audioCommand)
        {
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                db.AudioCommands.Remove(audioCommand);
                await db.SaveChangesAsync();
            }
            await LoadAudioCommands();
        }

        public async Task<bool> CommandExists(string command)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.AudioCommands.Find(x => x.CommandName == command).AnyAsync();
        }

        public Dictionary<string, PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand> GetAudioCommands()
        {
            return Commands.ToDictionary();
        }

        public async Task<List<PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand>> GetAllAsync()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return (await db.AudioCommands.GetAllAsync()).ToList();
        }

        public async Task<PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand?> GetAudioCommand(Guid id)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.AudioCommands.Find(x => x.Id == id).FirstOrDefaultAsync();
        }

        public List<string> GetAudioFiles()
        {
            return AudioFileHelper.GetAudioFiles().ToList();
        }

        public async Task RunCommand(CommandEventArgs e)
        {
            if (Commands.ContainsKey(e.Command) == false) return;
            var command = Commands[e.Command];
            if (command.Disabled) return;

            if (Bot.Commands.CommandHandler.CheckIfAllowedInSharedChat(e, Commands[e.Command]) == false) return;

            if (command.SayCooldown)
            {
                if (await CommandHandler.IsCoolDownExpiredWithMessage(e.Name, e.DisplayName, e.Command) == false)
                {
                    usageTracker?.Record(Analytics.UsageCategories.CommandCooldown, e.Command.ToLowerInvariant(), e.UserId);
                    return;
                }
            }
            else
            {
                if (await CommandHandler.IsCoolDownExpired(e.Name, e.Command) == false) return;
            }

            if (await CommandHandler.CheckPermission(Commands[e.Command], e) == false)
            {
                return;
            }

            if (!await commandCostService.TryChargeAsync(command, e)) return;

            await RunCommand(Commands[e.Command], e);
        }

        public override async Task Register()
        {
            var moduleName = "AudioCommands";
            await RegisterDefaultCommand("addaudiocommand", this, moduleName, Rank.Streamer);
            await RegisterDefaultCommand("refreshaudiocommands", this, moduleName, Rank.Streamer);
            await RegisterDefaultCommand("disableaudiocommand", this, moduleName, Rank.Streamer);
            await RegisterDefaultCommand("enableaudiocommand", this, moduleName, Rank.Streamer);
            await LoadAudioCommands();
            logger.LogInformation("Registered {moduleName}", moduleName);

        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            if (e.Command.Equals("addaudiocommand"))
            {
                await AddAudioCommand(e);
                return CommandResult.Ok();
            }

            if (e.Command.Equals("refreshaudiocommands"))
            {
                await RefreshAudio();
                return CommandResult.Ok();
            }

            if (e.Command.Equals("disableaudiocommand"))
            {
                await ToggleAudioCommandDisable(e, true);
                return CommandResult.Ok();
            }

            if (e.Command.Equals("enableaudiocommand"))
            {
                await ToggleAudioCommandDisable(e, false);
                return CommandResult.Ok();
            }
            return CommandResult.Ok();
        }

        private async Task RunCommand(PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand audioCommand, CommandEventArgs e)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var actionManagement = scope.ServiceProvider.GetRequiredService<IActionManagementService>();
            var actionService = scope.ServiceProvider.GetRequiredService<IAction>();

            var action = new ActionType
            {
                Name = $"Audio Command: {audioCommand.CommandName}",
                Group = "Audio Commands",
                Enabled = true,
                ConcurrentAction = true,
                OnlineOnly = false,
                SubActions =
                [
                    new PlaySoundType
                    {
                        File = audioCommand.AudioFile,
                        Enabled = true,
                    }
                ]
            };

            await actionService.EnqueueAction(CommandEventArgsConverter.ToDictionary(e), action);

            if (Commands[e.Command].GlobalCooldown > 0)
            {
                var globalCooldown = CooldownHelper.CalculateCooldown(Commands[e.Command].GlobalCooldown, Commands[e.Command].GlobalCooldownMax);
                await CommandHandler.AddGlobalCooldown(e.Command, globalCooldown);
            }
            if (Commands[e.Command].UserCooldown > 0)
            {
                var userCooldown = CooldownHelper.CalculateCooldown(Commands[e.Command].UserCooldown, Commands[e.Command].UserCooldownMax);
                await CommandHandler.AddCoolDown(e.Name, e.Command, userCooldown);
            }
        }

        private async Task ToggleAudioCommandDisable(CommandEventArgs e, bool disabled)
        {
            if (!Commands.TryGetValue(e.Arg, out PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand? value)) return;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var command = await db.AudioCommands.Find(x => x.CommandName.Equals(e.Arg)).FirstOrDefaultAsync();
                if (command == null)
                {
                    await ServiceBackbone.SendChatMessage(language.Get("audiocommands.fail.enable").Replace("(command)", e.Arg));
                    return;
                }
                command.Disabled = disabled;
                value.Disabled = disabled;
                db.AudioCommands.Update(command);
                await db.SaveChangesAsync();
            }
            await ServiceBackbone.SendChatMessage(language.Get("audiocommands.success.enable").Replace("(command)", e.Arg));
        }

        private async Task RefreshAudio()
        {
            await LoadAudioCommands();
        }

        private async Task AddAudioCommand(CommandEventArgs e)
        {
            try
            {
                var newAudioCommand = JsonSerializer.Deserialize<PenguinTwitchBot.Database.Bot.Models.Commands.AudioCommand>(e.Arg);
                if (newAudioCommand != null)
                {
                    await AddAudioCommand(newAudioCommand);
                    await ServiceBackbone.SendChatMessage(language.Get("audiocommands.success.add"));
                }
                else
                {
                    await ServiceBackbone.SendChatMessage(language.Get("audiocommands.fail.add"));
                }

            }
            catch (Exception err)
            {
                logger.LogError(err, "Failed to add audio command");
            }
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting {moduledname}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}