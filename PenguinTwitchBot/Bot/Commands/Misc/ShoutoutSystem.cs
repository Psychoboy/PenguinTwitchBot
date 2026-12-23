using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Bot.Ai;
using PenguinTwitchBot.Bot.Commands.Shoutout;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Misc
{
    public class ShoutoutSystem : BaseCommandService, IHostedService, IAutoShoutoutService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ITwitchService _twitchService;
        private readonly ILogger<ShoutoutSystem> _logger;
        private readonly IClipService _clipService;
        private readonly IShoutoutSettingsService _settingsService;
        private readonly IDefaultCommandTriggerService _triggers;
        private DateTime LastShoutOut = DateTime.UtcNow;
        private readonly Dictionary<string, DateTime> UserLastShoutout = [];

        public ShoutoutSystem(
            ILogger<ShoutoutSystem> logger,
            IServiceScopeFactory scopeFactory,
            ITwitchService twitchService,
            IServiceBackbone serviceBackbone,
            ICommandHandler commandHandler,
            Application.Notifications.IPenguinDispatcher dispatcher,
            IClipService clipService,
            IShoutoutSettingsService settingsService,
            IDefaultCommandTriggerService triggers
            ) : base(serviceBackbone, commandHandler, "ShoutoutSystem", dispatcher)
        {
            _scopeFactory = scopeFactory;
            _twitchService = twitchService;
            _logger = logger;
            _clipService = clipService;
            _settingsService = settingsService;
            _triggers = triggers;
        }

        public const string TriggerCommandName = "shoutout";

        public async Task<List<AutoShoutout>> GetAutoShoutoutsAsync()
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.AutoShoutouts.GetAsync(orderBy: (x => x.OrderBy(y => y.Name)));
        }

        public async Task AddAutoShoutout(AutoShoutout autoShoutout)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var normalizedName = UsernameNormalizer.Normalize(autoShoutout.Name);
            var autoShoutExists = await db.AutoShoutouts.Find(x => x.Name.Equals(normalizedName)).FirstOrDefaultAsync();
            if (autoShoutExists != null)
            {
                _logger.LogWarning("{name} autoshoutout already exists.", LogSanitizer.Clean(normalizedName));
                return;
            }
            autoShoutout.Name = normalizedName;
            await db.AutoShoutouts.AddAsync(autoShoutout);
            await db.SaveChangesAsync();
        }

        public async Task DeleteAutoShoutout(AutoShoutout autoShoutout)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.AutoShoutouts.Remove(autoShoutout);
            await db.SaveChangesAsync();
        }

        public async Task OnChatMessage(ChatMessageEventArgs e)
        {
            if (ServiceBackbone.IsOnline == false) return;
            var normalizedName = UsernameNormalizer.Normalize(e.Name);
            var settings = await _settingsService.GetAsync();
            AutoShoutout? autoShoutout = null;
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var beforeTime = DateTime.UtcNow.AddHours(-settings.CooldownHours);
                autoShoutout = await db.AutoShoutouts.Find(x => x.Name.Equals(normalizedName) && x.LastShoutout < beforeTime).FirstOrDefaultAsync();
            }
            if (autoShoutout != null)
            {
                await Shoutout(normalizedName, autoShoutout.AutoPlayClip, settings, new CommandEventArgs
                {
                    Name = e.Name,
                    DisplayName = e.DisplayName,
                    UserId = e.UserId,
                    IsSub = e.IsSub,
                    IsMod = e.IsMod,
                    IsVip = e.IsVip,
                    IsBroadcaster = e.IsBroadcaster,
                }, "auto");
            }
        }

        private async Task Shoutout(string name, bool playClip, ShoutoutSettings settings, CommandEventArgs by, string source)
        {
            AutoShoutout? autoShoutout = null;
            var normalizedName = UsernameNormalizer.Normalize(name);
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                autoShoutout = await db.AutoShoutouts.Find(x => x.Name.Equals(normalizedName)).FirstOrDefaultAsync();
            }

            await UpdateLastShoutout(autoShoutout);
            var userId = await _twitchService.GetUserId(name);
            if (userId == null) return;

            var game = await _twitchService.GetCurrentGame(userId);
            if (string.IsNullOrWhiteSpace(game)) game = settings.UnknownGameText;

            if (settings.SendChatMessage) await SendShoutoutMessage(name, userId, game, autoShoutout, settings);
            if (playClip) await _clipService.PlayRandomClipForStreamer(name);
            if (settings.SendTwitchShoutout) await TwitchShoutOut(userId);
            await FireTriggerAsync(name, userId, game, by, source);
        }

        private async Task FireTriggerAsync(string name, string userId, string game, CommandEventArgs by, string source)
        {
            TwitchApi.Models.Users.User? user = null;
            try
            {
                (await _twitchService.GetUsersByIdsAsync([userId]))?.TryGetValue(userId, out user);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Couldn't look up {Name} for the shoutout trigger.", LogSanitizer.Clean(name));
            }

            try
            {
                by.Command = TriggerCommandName;
                by.SkipCost = true;
                by.SkipLock = true;
                await _triggers.TriggerDefaultCommandEventAsync(TriggerCommandName, DefaultCommandEventTypes.ShoutoutSent, by,
                    ShoutoutVariables(user?.Login ?? name, user?.DisplayName ?? name, userId, game, user?.ProfileImageUrl ?? "", source));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Shoutout trigger for {Name} failed.", LogSanitizer.Clean(name));
            }
        }

        public static Dictionary<string, string> ShoutoutVariables(string login, string displayName, string userId, string game, string avatarUrl, string source) => new()
        {
            ["ShoutoutUser"] = login,
            ["ShoutoutDisplayName"] = displayName,
            ["ShoutoutUserId"] = userId,
            ["ShoutoutGame"] = game,
            ["ShoutoutAvatarUrl"] = avatarUrl,
            ["ShoutoutSource"] = source,
        };

        private async Task SendShoutoutMessage(string name, string userId, string game, AutoShoutout? autoShoutout, ShoutoutSettings settings)
        {

            var message = "";
            if (autoShoutout?.UseAi ?? settings.CommandUsesAi)
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var streamTitle = await _twitchService.GetUserStreamTitle(userId);
                    var bio = await _twitchService.GetUserBio(userId);
                    var shoutoutAi = scope.ServiceProvider.GetService<IShoutoutAi>();
                    if (shoutoutAi != null)
                    {
                        message = await shoutoutAi.GetShoutoutForStreamer(
                            name,
                            game,
                            streamTitle ?? "No Title",
                            bio ?? "No Bio",
                            autoShoutout?.AdditionalPrompt ?? string.Empty
                        );
                    }
                } catch (Exception ex)
                {
                    _logger.LogError(ex, "Error generating AI shoutout for {name}", name);
                }
            }

            if (string.IsNullOrWhiteSpace(message))
            {

                message = settings.DefaultMessage;
                if (autoShoutout != null && !string.IsNullOrWhiteSpace(autoShoutout.CustomMessage))
                {
                    message = autoShoutout.CustomMessage;
                }
            } else
            {
                message = message.Trim() + " https://twitch.tv/(name)";
            }

            message = message.Replace("(name)", name).Replace("(game)", game);
            await ServiceBackbone.SendChatMessage(message, false);
        }


        private async Task TwitchShoutOut(string userId)
        {

            if (LastShoutOut.AddMinutes(2) < DateTime.UtcNow)
            {
                if (UserLastShoutout.TryGetValue(userId, out DateTime value))
                {
                    if (value.AddMinutes(60) > DateTime.UtcNow) return;
                }
                if (ServiceBackbone.IsOnline == false) return;
                var result = await _twitchService.ShoutoutStreamer(userId);
                if (result == ShoutoutResponseEnum.Success)
                {
                    LastShoutOut = DateTime.UtcNow;
                    UserLastShoutout[userId] = DateTime.UtcNow;
                }
            }
        }

        private async Task UpdateLastShoutout(AutoShoutout? autoShoutout)
        {
            if (autoShoutout == null) return;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            autoShoutout.LastShoutout = DateTime.UtcNow;
            db.AutoShoutouts.Update(autoShoutout);
            await db.SaveChangesAsync();
        }

        public async Task<AutoShoutout?> GetAutoShoutoutAsync(Guid id)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.AutoShoutouts.Find(x => x.Id == id).FirstOrDefaultAsync();
        }

        public async Task UpdateAutoShoutoutAsync(AutoShoutout autoShoutout)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.AutoShoutouts.Update(autoShoutout);
            await db.SaveChangesAsync();
        }

        public override async Task Register()
        {
            var moduleName = "ShoutoutSystem";
            await RegisterDefaultCommand("shoutout", this, moduleName, Rank.Vip);
            await RegisterDefaultCommand("so", this, moduleName, Rank.Vip);
            _logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            switch (command.CommandProperties.CommandName)
            {
                case "shoutout":
                case "so":
                    if (e.Args.Count != 0 == false)
                    {
                        return CommandResult.SkipCooldown("Missing shoutout target");
                    }
                    var settings = await _settingsService.GetAsync();
                    await Shoutout(e.TargetUser, settings.CommandPlaysClip, settings, e, "command");
                    return CommandResult.Ok();
            }
            return CommandResult.NoOp();
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Starting {moduledname}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
