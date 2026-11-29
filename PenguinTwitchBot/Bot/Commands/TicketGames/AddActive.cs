using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using System.Timers;
using Timer = System.Timers.Timer;

namespace PenguinTwitchBot.Bot.Commands.TicketGames
{
    public class AddActive(
        ILogger<AddActive> logger,
        IServiceBackbone serviceBackbone,
        IPointsSystem pointSystem,
        ICommandHandler commandHandler,
        Application.Notifications.IPenguinDispatcher dispatcher,
        IGameSettingsService gameSettingsService
        ) : BaseCommandService(serviceBackbone, commandHandler, GAMENAME, dispatcher), IHostedService
    {
        protected readonly Timer _pointsToActiveCommandTimer = new(1000);
        private readonly Lock _pointsLock = new();
        private long _pointsToGiveOut = 0;
        private DateTime _lastPointsGivenOut = DateTime.UtcNow;

        public static readonly string GAMENAME = "AddActive";
        public static readonly string MAX_POINTS = "MaxPoints";
        public static readonly string DELAY = "Delay";
        public static readonly string MESSAGE = "Message";

        public override async Task Register()
        {
            var moduleName = "AddActive";
            await RegisterDefaultCommand("addactive", this, moduleName, Rank.Streamer);
            await pointSystem.RegisterDefaultPointForGame(ModuleName);
            logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommandDefaultName(e.Command);
            switch (command)
            {
                case "addactive":
                    {
                        if (long.TryParse(e.Args[0], out long amount))
                        {
                            await AddActivePoints(amount);
                        }
                        break;
                    }
            }
            return CommandResult.Ok();
        }

        public async Task AddActivePoints(long amount)
        {
            var maxPoints = await gameSettingsService.GetIntSetting(ModuleName, MAX_POINTS, 100);
            if (maxPoints > 0 && amount > maxPoints) amount = maxPoints;
            lock (_pointsLock)
            {
                _lastPointsGivenOut = GetDateTime();
                _pointsToGiveOut += amount;
            }
        }

        protected virtual DateTime GetDateTime()
        {
            return DateTime.UtcNow;
        }

        private async void OnActiveCommandTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            await SendTickets();
        }

        public async Task SendTickets()
        {
            _pointsToActiveCommandTimer.Stop();
            long pointsToSend = 0;
            try
            {
                var delay = await gameSettingsService.GetIntSetting(ModuleName, DELAY, 5);
                lock (_pointsLock)
                {
                    if (_pointsToGiveOut > 0 && _lastPointsGivenOut.AddSeconds(delay) < GetDateTime())
                    {
                        pointsToSend = _pointsToGiveOut;
                        _pointsToGiveOut = 0;
                    }
                }

                if (pointsToSend > 0)
                {
                    var pointType = await pointSystem.GetPointTypeForGame(ModuleName);
                    await pointSystem.AddPointsToActiveUsers(pointType.Id, pointsToSend);

                    var message = await gameSettingsService.GetStringSetting(ModuleName, MESSAGE, "Sending {Amount} {PointType} to all active users.");
                    message = message
                        .Replace("{Amount}", pointsToSend.ToString("n0"), StringComparison.OrdinalIgnoreCase)
                        .Replace("{PointType}", pointType.Name, StringComparison.OrdinalIgnoreCase);

                    await ServiceBackbone.SendChatMessage(message);
                }
            }
            catch (Exception ex)
            {
                if (pointsToSend > 0)
                {
                    lock (_pointsLock)
                    {
                        _pointsToGiveOut += pointsToSend;
                    }
                }
                logger.LogError(ex, "Error sending tickets");
            }
            finally
            {
                _pointsToActiveCommandTimer.Start();
            }
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting {moduledname}", ModuleName);
            _pointsToActiveCommandTimer.Elapsed += OnActiveCommandTimerElapsed;
            _pointsToActiveCommandTimer.Start();
            await Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {moduledname}", ModuleName);
            _pointsToActiveCommandTimer.Elapsed -= OnActiveCommandTimerElapsed;
            _pointsToActiveCommandTimer.Stop();
            return Task.CompletedTask;
        }
    }
}
