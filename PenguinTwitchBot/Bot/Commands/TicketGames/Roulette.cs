using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.PastyGames;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Commands.TicketGames
{
    public class Roulette : BaseCommandService, IHostedService
    {
        private readonly ConcurrentDictionary<string, long> TotalGambled = new();
        private readonly ILogger<Roulette> _logger;
        private readonly IGameSettingsService _gameSettings;
        private readonly IPointsSystem _pointsSystem;
        private readonly IDefaultCommandTriggerService _defaultCommandTriggerService;

        public static readonly string GAMENAME = "Roulette";
        public static readonly string NO_ARGS = "NoArgs";
        public static readonly string BAD_ARGS = "BadArgs";
        public static readonly string LESS_THAN_ZERO = "LessThanZero";
        public static readonly string NOT_ENOUGH = "NotEnough";
        public static readonly string WIN_MESSAGE = "WinMessage";
        public static readonly string LOSE_MESSAGE = "LoseMessage";
        public static readonly string REACHED_LIMIT = "ReachedLimit";
        public static readonly string MUST_BEAT = "MustBeatValue";
        public static readonly string MAX_AMOUNT = "MaxAmount";
        public static readonly string MAX_PER_BET = "MaxPerBet";
        public static readonly string ONLINE_ONLY = "OnlineOnly";

        public Roulette(
            IServiceBackbone serviceBackbone,
            IPointsSystem pointsSystem,
            IGameSettingsService gameSettingsService,
            ICommandHandler commandHandler,
            Application.Notifications.IPenguinDispatcher dispatcher,
            ILogger<Roulette> logger,
            IDefaultCommandTriggerService defaultCommandTriggerService
        ) : base(serviceBackbone, commandHandler, GAMENAME, dispatcher)
        {
            _pointsSystem = pointsSystem;
            ServiceBackbone.StreamStarted += OnStreamStarted;
            _logger = logger;
            _gameSettings = gameSettingsService;
            _defaultCommandTriggerService = defaultCommandTriggerService;
        }

        private Task OnStreamStarted(object? sender, EventArgs _)
        {
            TotalGambled.Clear();
            return Task.CompletedTask;
        }

        public override async Task Register()
        {
            var moduleName = "Roulette";
            await RegisterDefaultCommand("roulette", this, moduleName, Rank.Viewer, userCooldown: 1200);
            await _pointsSystem.RegisterDefaultPointForGame(ModuleName);
            _logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            switch (command.CommandProperties.CommandName)
            {
                case "roulette":
                    {
                        var configuredMaxAmount = await _gameSettings.GetIntSetting(
                            Roulette.GAMENAME,
                            Roulette.MAX_AMOUNT,
                            1000);
                        var MaxAmount = configuredMaxAmount <= 0
                            ? (int)await MaxBetSettings.GetPointTypeDefaultForGameAsync(_pointsSystem, _gameSettings, GAMENAME)
                            : Math.Clamp(configuredMaxAmount, 1, MaxBetSettings.MaximumAllowedBet);
                        var MustBeatValue = await _gameSettings.GetIntSetting(
                            GAMENAME,
                            MUST_BEAT,
                            52);
                        var configuredMaxPerBet = await _gameSettings.GetIntSetting(
                            GAMENAME,
                            MAX_PER_BET,
                            500);
                        var MaxPerBet = configuredMaxPerBet <= 0
                            ? MaxAmount
                            : Math.Clamp(configuredMaxPerBet, 1, MaxAmount);
                        if (await _gameSettings.GetBoolSetting(GAMENAME, ONLINE_ONLY, true))
                        {
                            if (ServiceBackbone.IsOnline == false) return CommandResult.Ok();
                        }

                        if (e.Args.Count == 0)
                        {
                            var noArgs = await _gameSettings.GetStringSetting(
                            Roulette.GAMENAME,
                            Roulette.NO_ARGS,
                            "To roulette please do !roulette Amount/All/Max replacing amount with how many you would like to risk.");
                            await RespondWithMessage(e, noArgs);
                            return CommandResult.SkipCooldown("Missing bet argument");
                        }
                        var amount = e.Args[0];
                        if (amount.Equals("all", StringComparison.OrdinalIgnoreCase) ||
                            amount.Equals("max", StringComparison.OrdinalIgnoreCase))
                        {
                            var viewerPoints = await _pointsSystem.GetUserPointsByUsernameAndGame(e.Name, ModuleName);
                            amount = viewerPoints.Points.ToString();
                        }

                        if (!long.TryParse(amount, out var amountToBet))
                        {
                            var badArgs = await _gameSettings.GetStringSetting(
                                Roulette.GAMENAME,
                                Roulette.BAD_ARGS,
                                "The amount must be a number, max, or all"
                            );
                            await RespondWithMessage(e, badArgs);
                            return CommandResult.SkipCooldown("Invalid bet argument");
                        }

                        if (amountToBet <= 0)
                        {
                            var lessThanZero = await _gameSettings.GetStringSetting(
                            Roulette.GAMENAME,
                            Roulette.LESS_THAN_ZERO,
                            "The amount needs to be greater then 0");
                            await RespondWithMessage(e, lessThanZero);
                            return CommandResult.SkipCooldown("Bet must be positive");
                        }

                        if (amountToBet > (await _pointsSystem.GetUserPointsByUsernameAndGame(e.Name, ModuleName)).Points)
                        {
                            var notEnough = await _gameSettings.GetStringSetting(
                                Roulette.GAMENAME,
                                Roulette.NOT_ENOUGH,
                                "You don't have that many."
                            );
                            await RespondWithMessage(e, notEnough);
                            return CommandResult.SkipCooldown("Insufficient points");
                        }

                        if (amountToBet > MaxPerBet) amountToBet = MaxPerBet;
                        
                        var pointType = await _gameSettings.GetPointTypeForGame(GAMENAME);
                        if (TotalGambled.TryGetValue(e.Name, out var userTotalGambled))
                        {
                            if (userTotalGambled >= MaxAmount)
                            {
                                var reachedLimit = await _gameSettings.GetStringSetting(
                                    Roulette.GAMENAME,
                                    Roulette.REACHED_LIMIT,
                                    "You have reached your max per stream limit for !roulette ({MaxAmount} {PointsName})."
                                );
                                reachedLimit = reachedLimit
                                    .Replace("{MaxAmount}", MaxAmount.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                    .Replace("{PointsName}", pointType.Name, StringComparison.OrdinalIgnoreCase);
                                await RespondWithMessage(e, reachedLimit);
                                return CommandResult.SkipCooldown("Reached max roulette limit");
                            }
                            if (userTotalGambled + amountToBet > MaxAmount)
                            {
                                amountToBet = MaxAmount - TotalGambled[e.Name];
                            }
                        }
                        else
                        {
                            TotalGambled[e.Name] = 0;
                        }

                        TotalGambled[e.Name] += amountToBet;
                        
                        var value = StaticTools.Next(100);
                        if (value > MustBeatValue)
                        {
                            var totalPoints = await _pointsSystem.AddPointsByUserIdAndGame(e.UserId, ModuleName, amountToBet);
                            var winMessage = await _gameSettings.GetStringSetting(
                                GAMENAME,
                                WIN_MESSAGE,
                                "{Name} rolled a {Rolled} and won {WonPoints} {PointsName} in the roulette and now has {TotalPoints} {PointsName}! FeelsGoodMan Rouletted {TotalBet} of {MaxBet} limit per stream"
                                );
                            winMessage = winMessage
                                .Replace("{Name}", e.DisplayName, StringComparison.OrdinalIgnoreCase)
                                .Replace("{Rolled}", value.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{WonPoints}", amountToBet.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{PointsName}", pointType.Name, StringComparison.OrdinalIgnoreCase)
                                .Replace("{TotalPoints}", totalPoints.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{TotalBet}", TotalGambled[e.Name].ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{MaxBet}", MaxAmount.ToString("N0"), StringComparison.OrdinalIgnoreCase);
                            await SendChatMessage(winMessage);
                            await _defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                                "roulette",
                                DefaultCommandEventTypes.RouletteWin,
                                e,
                                new Dictionary<string, string>
                                {
                                    ["BetAmount"] = amountToBet.ToString("N0"),
                                    ["RolledValue"] = value.ToString(),
                                    ["TotalBet"] = TotalGambled[e.Name].ToString("N0"),
                                    ["TotalPoints"] = totalPoints.ToString("N0")
                                });
                        }
                        else
                        {
                            await _pointsSystem.RemovePointsFromUserByUserIdAndGame(e.UserId, ModuleName, amountToBet);
                            var totalPoints = await _pointsSystem.GetUserPointsByUserIdAndGame(e.UserId, ModuleName);
                            var loseMessage = await _gameSettings.GetStringSetting(
                                GAMENAME,
                                LOSE_MESSAGE,
                                "{Name} rolled a {Rolled} and lost {WonPoints} {PointsName} in the roulette and now has {TotalPoints} {PointsName}! FeelsGoodMan Rouletted {TotalBet} of {MaxBet} limit per stream"
                                );
                            loseMessage = loseMessage
                                .Replace("{Name}", e.DisplayName, StringComparison.OrdinalIgnoreCase)
                                .Replace("{Rolled}", value.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{WonPoints}", amountToBet.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{PointsName}", pointType.Name, StringComparison.OrdinalIgnoreCase)
                                .Replace("{TotalPoints}", totalPoints.Points.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{TotalBet}", TotalGambled[e.Name].ToString("N0"), StringComparison.OrdinalIgnoreCase)
                                .Replace("{MaxBet}", MaxAmount.ToString("N0"), StringComparison.OrdinalIgnoreCase);
                            await SendChatMessage(loseMessage);
                            await _defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                                "roulette",
                                DefaultCommandEventTypes.RouletteLose,
                                e,
                                new Dictionary<string, string>
                                {
                                    ["BetAmount"] = amountToBet.ToString("N0"),
                                    ["RolledValue"] = value.ToString(),
                                    ["TotalBet"] = TotalGambled[e.Name].ToString("N0"),
                                    ["TotalPoints"] = totalPoints.Points.ToString("N0")
                                });
                        }
                    }
                    return CommandResult.Ok();
            }
            return CommandResult.NoOp();
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Started {moduledname}", ModuleName);
            
            await  Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
