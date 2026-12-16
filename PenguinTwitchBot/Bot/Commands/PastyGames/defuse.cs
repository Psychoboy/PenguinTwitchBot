using PenguinTwitchBot.Application.Alert.Notification;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Bot.Alerts;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Extensions;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("PenguinTwitchBot.Test")]
namespace PenguinTwitchBot.Bot.Commands.PastyGames
{
    public class Defuse(
        IPointsSystem pointsSystem,
        IServiceBackbone serviceBackbone,
        IGameSettingsService gameSettingsService,
        IViewerFeature viewerFeature,
        Application.Notifications.IPenguinDispatcher dispatcher,
        ILogger<Defuse> logger,
        ICommandHandler commandHandler,
        IDefaultCommandTriggerService defaultCommandTriggerService
            ) : BaseCommandService(serviceBackbone, commandHandler, GAMENAME, dispatcher), IHostedService
    {
        //For Game Settings
        public static readonly string GAMENAME = "Defuse";
        public static readonly string WIRES = "Wires";
        public static readonly string NO_ARGS = "NoArgs";
        public static readonly string NOT_ENOUGH = "NotEnough";
        public static readonly string STARTING = "Starting";
        public static readonly string SUCCESS = "Success";
        public static readonly string FAIL = "Failure";
        public static readonly string COST = "Cost";
        public static readonly string WIN_MULTIPLIER = "WinMultiplier";
        public const double DEFAULT_WIN_MULTIPLIER = 3.0;
        public const double MINIMUM_WIN_MULTIPLIER = 2.0;

        internal ITools Tools { get; set; } = new Tools();


        public override async Task Register()
        {
            var moduleName = "Defuse";
            await RegisterDefaultCommand("defuse", this, moduleName, userCooldown: 10);
            await pointsSystem.RegisterDefaultPointForGame(ModuleName);
            logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            if (!command.CommandProperties.CommandName.Equals("defuse")) return CommandResult.NoOp();
            var wires = await GetWires();
            if (string.IsNullOrEmpty(e.Arg) || !wires.Contains(e.Arg.Trim()))
            {
                var noArgMessage = await gameSettingsService.GetStringSetting(GAMENAME, NO_ARGS, "you need to choose one of these wires to cut: {Wires}");
                noArgMessage = await ReplaceVariables(noArgMessage, e.Name, "", 0, wires);
                await ServiceBackbone.ResponseWithMessage(e, noArgMessage);
                return CommandResult.SkipCooldown("Invalid wire argument");
            }

            var cost = await GetCost();

            if (!(await pointsSystem.RemovePointsFromUserByUserIdAndGame(e.UserId, ModuleName, cost)))
            {
                var notEnough = await gameSettingsService.GetStringSetting(GAMENAME, NOT_ENOUGH, "Sorry it costs {Cost} {PointType} to defuse the bomb which you do not have.");
                notEnough = await ReplaceVariables(notEnough, e.Name, "", cost, wires);
                await ServiceBackbone.ResponseWithMessage(e, notEnough);
                return CommandResult.SkipCooldown("Insufficient points");
            }
            await RunGame(e, wires, cost);
            return CommandResult.Ok();
        }

        internal async Task RunGame(CommandEventArgs e, List<string> wires, int cost)
        {
            var chosenWire = wires.RandomElement();
            var nameWithTitle = await viewerFeature.GetNameWithTitle(e.Name);
            var starting = await gameSettingsService.GetStringSetting(GAMENAME, STARTING, "The bomb is beeping and {Name} cuts the {Wire} wire... ");
            starting = await ReplaceVariables(starting, nameWithTitle, e.Arg, cost, wires);
            var startMessage = starting;
            if (chosenWire.Equals(e.Arg, StringComparison.OrdinalIgnoreCase))
            {
                var multiplier = MaxBetSettings.ClampPayoutMultiplier(
                    await gameSettingsService.GetDoubleSetting(GAMENAME, WIN_MULTIPLIER, DEFAULT_WIN_MULTIPLIER), MINIMUM_WIN_MULTIPLIER);
                var (min, max) = GetPayoutRange(cost, multiplier);
                var value = Tools.Next(min, max + 1);
                await pointsSystem.AddPointsByUserIdAndGame(e.UserId, ModuleName, value);
                var success = await gameSettingsService.GetStringSetting(GAMENAME, SUCCESS, "The bomb goes silent. As a thank for saving the day you got awarded {Points} {PointType}");
                success = await ReplaceVariables(success, nameWithTitle, e.Arg, value, wires);
                await ServiceBackbone.SendChatMessage(startMessage + success);

                await dispatcher.Publish(new QueueAlert(new AlertImage().Generate("defuse.gif,8")));

                // Trigger default command event for success
                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                    "defuse",
                    DefaultCommandEventTypes.DefuseSuccess,
                    e,
                    new Dictionary<string, string>
                    {
                        { "WinAmount", value.ToString("N0") },
                        { "ChosenWire", e.Arg },
                        { "CorrectWire", chosenWire }
                    });
            }
            else
            {
                var fail = await gameSettingsService.GetStringSetting(GAMENAME, FAIL, "BOOM!!! The bomb explodes, you lose {Points} {PointType}.");
                fail = await ReplaceVariables(fail, nameWithTitle, e.Arg, cost, wires);
                await ServiceBackbone.SendChatMessage(startMessage + fail);
                await dispatcher.Publish(new QueueAlert(new AlertImage().Generate("detonated.gif,10")));

                // Trigger default command event for failure
                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                    "defuse",
                    DefaultCommandEventTypes.DefuseFailure,
                    e,
                    new Dictionary<string, string>
                    {
                        { "LoseAmount", cost.ToString("N0") },
                        { "ChosenWire", e.Arg },
                        { "CorrectWire", chosenWire }
                    });
            }
        }

        internal static (int Min, int Max) GetPayoutRange(int cost, double multiplier)
        {
            var average = Math.Floor(cost * multiplier);
            var spread = Math.Floor(cost / multiplier);
            return ((int)Math.Min(average - spread, int.MaxValue - 1), (int)Math.Min(average + spread, int.MaxValue - 1));
        }

        private async Task<string> ReplaceVariables(string msg, string name, string wire, int points, List<string> wires)
        {
            return msg
                .Replace("{Wires}", string.Join(", ", wires), StringComparison.OrdinalIgnoreCase)
                .Replace("{Wire}", wire, StringComparison.OrdinalIgnoreCase)
                .Replace(GameSettingsService.COST, (await GetCost()).ToString("N0"), StringComparison.OrdinalIgnoreCase)
                .Replace(GameSettingsService.POINT_TYPE,(await pointsSystem.GetPointTypeForGame(ModuleName)).Name, StringComparison.OrdinalIgnoreCase)
                .Replace(GameSettingsService.NAME, name, StringComparison.OrdinalIgnoreCase)
                .Replace(GameSettingsService.POINTS, points.ToString("N0"), StringComparison.OrdinalIgnoreCase);
        }

        private Task<int> GetCost()
        {
            return gameSettingsService.GetIntSetting(
                Defuse.GAMENAME, Defuse.COST, 500
            );
        }

        private Task<List<string>> GetWires()
        {
            return gameSettingsService.GetStringListSetting(GAMENAME, WIRES, ["red", "blue", "yellow"]);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Started {moduledname}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
