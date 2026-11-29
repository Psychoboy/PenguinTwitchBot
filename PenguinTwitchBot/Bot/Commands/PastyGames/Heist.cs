using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Commands.PastyGames
{
    public class Heist(
        IPointsSystem pointsSystem,
        IGameSettingsService gameSettingsService,
        IServiceBackbone serviceBackbone,
        ILogger<Heist> logger,
        ICommandHandler commandHandler,
        TimeProvider timeProvider,
        Application.Notifications.IPenguinDispatcher dispatcher,
        ITools tools,
        IDefaultCommandTriggerService defaultCommandTriggerService
            ) : BaseCommandService(serviceBackbone, commandHandler, GAMENAME, dispatcher), IHostedService
    {
        private sealed record PendingRefund(string Key, string Username, long Amount);

        private readonly List<Participant> Entered = [];
        private readonly List<Participant> Survivors = [];
        private readonly List<Participant> Caught = [];
        private readonly ConcurrentDictionary<string, PendingRefund> _pendingRefunds = new(StringComparer.Ordinal);
        private readonly Lock _stateLock = new();
        private long _roundId = 0;
        private ITimer? JoinTimer;
        private State GameState = State.NotRunning;
        private int CurrentStoryPart = 0;
        private readonly string CommandName = "heist";

        //Members for Game Settings
        public static readonly string GAMENAME = "Heist";

        //Int settings for the game
        public static readonly string COOLDOWN = "Cooldown";
        public static readonly string JOINTIME = "JoinTime";
        public static readonly string MINBET = "MinBet";
        public static readonly string WIN_MULTIPLIER = "WinMultiplier";

        //String settings for the game
        public static readonly string GAMEFINISHING = "GameFinishing";
        public static readonly string GAMESTARTING = "GameStarting";
        public static readonly string ALREADYJOINED = "AlreadyJoined";
        public static readonly string INVALIDARGS = "NoArgs";
        public static readonly string INVALIDBET = "InvalidBet";
        public static readonly string NOTENOUGHPOINTS = "NotEnoughPoints";
        public static readonly string STAGEONE = "StageOne";
        public static readonly string STAGETWO = "StageTwo";
        public static readonly string STAGETHREE = "StageThree";
        public static readonly string STAGEFOUR = "StageFour";
        public static readonly string NOONEWON = "NoOneWon";
        public static readonly string NAMESTOLONG = "HeistEndedWithBoth";
        public static readonly string SURVIVORS = "HeistEnded";

        public enum State
        {
            NotRunning,
            Running,
            Finishing
        }

        public class Participant
        {
            public string Name = null!;
            public string DisplayName = null!;
            public long Bet = 0;
        }

        public override async Task Register()
        {
            var moduleName = "Heist";
            await RegisterDefaultCommand("heist", this, moduleName);
            await pointsSystem.RegisterDefaultPointForGame(ModuleName);
            logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        private async Task<bool> TryRefundAsync(PendingRefund refund)
        {
            _pendingRefunds.TryAdd(refund.Key, refund);
            try
            {
                var credited = await pointsSystem.AddPointsByUsernameAndGame(refund.Username, ModuleName, refund.Amount);
                if (credited > 0)
                {
                    _pendingRefunds.TryRemove(refund.Key, out _);
                    return true;
                }

                logger.LogWarning("Heist refund {RefundKey} for {Username} ({Amount}) returned 0; retaining for retry.", refund.Key, refund.Username, refund.Amount);
                return false;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error refunding Heist entry {RefundKey} for {Username} ({Amount}); retaining for retry.", refund.Key, refund.Username, refund.Amount);
                return false;
            }
        }

        private async Task RetryPendingRefundsAsync()
        {
            foreach (var refund in _pendingRefunds.Values)
            {
                await TryRefundAsync(refund);
            }
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            if (!command.CommandProperties.CommandName.Equals(CommandName)) return CommandResult.NoOp();

            if (!_pendingRefunds.IsEmpty)
            {
                await RetryPendingRefundsAsync();
            }

            bool isFinishing;
            bool isAlreadyJoined;
            lock (_stateLock)
            {
                isFinishing = GameState == State.Finishing;
                isAlreadyJoined = Entered.Exists(x => x.Name.Equals(e.Name));
            }

            if (isFinishing)
            {
                var message = await gameSettingsService.GetStringSetting(GAMENAME, GAMEFINISHING, "you can not join the heist now.");
                await ServiceBackbone.ResponseWithMessage(e, message); //GAMEFINISHING
                return CommandResult.SkipCooldown("Heist already finishing");
            }

            if (isAlreadyJoined)
            {
                var message = await gameSettingsService.GetStringSetting(GAMENAME, ALREADYJOINED, "you have already joined the heist.");
                await ServiceBackbone.ResponseWithMessage(e, message); //ALREADYJOINED
                return CommandResult.SkipCooldown("Already joined heist");
            }

            if (e.Args.Count == 0)
            {
                await SendInvalidArgsMessage(e, e.Command);
                return CommandResult.SkipCooldown("Missing bet argument");
            }

            var amountStr = e.Args.First();
            var maxBetLimit = await MaxBetSettings.GetForGameAsync(pointsSystem, gameSettingsService, ModuleName);
            var amount = 0L;
            if (amountStr.Equals("all", StringComparison.OrdinalIgnoreCase) ||
               amountStr.Equals("max", StringComparison.OrdinalIgnoreCase))
            {
                amount = await pointsSystem.GetMaxPointsByUserIdAndGame(e.UserId, ModuleName, maxBetLimit);
            }
            else if (amountStr.Contains('%'))
            {
                if (!MaxBetCalculator.TryParseBetPercentage(amountStr, out var fraction))
                {
                    await SendInvalidArgsMessage(e, e.Command);
                    return CommandResult.SkipCooldown("Invalid percentage bet");
                }

                amount = (long)(await pointsSystem.GetMaxPointsByUserIdAndGame(e.UserId, ModuleName, maxBetLimit) * fraction);
            }
            else if (!Int64.TryParse(amountStr, out amount))
            {
                await SendInvalidArgsMessage(e, e.Command);
                return CommandResult.SkipCooldown("Invalid bet amount");
            }
            var pointType = await pointsSystem.GetPointTypeForGame(GAMENAME);
            var minBet = await gameSettingsService.GetIntSetting(GAMENAME, MINBET, 10);
            if (amount > maxBetLimit || amount < minBet)
            {
                var message = await gameSettingsService.GetStringSetting(GAMENAME, INVALIDBET, "The max amount to join the heist is {MaxBet} {PointType} and must be greater then {MinBet} {PointType}");
                message = message
                    .Replace("{MaxBet}", maxBetLimit.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                    .Replace("{MinBet}", minBet.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                    .Replace("{PointType}", pointType.Name, StringComparison.OrdinalIgnoreCase);
                await ServiceBackbone.ResponseWithMessage(e, message); //INVALIDBET
                return CommandResult.SkipCooldown("Bet out of range");
            }

            if (!(await pointsSystem.RemovePointsFromUserByUserIdAndGame(e.UserId, ModuleName, amount)))
            {
                var message = await gameSettingsService.GetStringSetting(GAMENAME, NOTENOUGHPOINTS, "sorry you don't have that amount of {PointType} to enter the heist.");
                message = message.Replace("{PointType}", pointType.Name, StringComparison.OrdinalIgnoreCase);
                await ServiceBackbone.ResponseWithMessage(e, message); //NOTENOUGHPOINTS
                return CommandResult.SkipCooldown("Insufficient points");
            }

            bool startedNewGame = false;
            bool rejectedLate = false;
            bool rejectedDuplicate = false;
            long startedRoundId = 0;
            lock (_stateLock)
            {
                if (GameState == State.Finishing)
                {
                    rejectedLate = true;
                }
                else if (Entered.Exists(x => x.Name.Equals(e.Name)))
                {
                    rejectedDuplicate = true;
                }
                else
                {
                    if (GameState == State.NotRunning)
                    {
                        GameState = State.Running;
                        startedRoundId = ++_roundId;
                        startedNewGame = true;
                    }
                    Entered.Add(new Participant
                    {
                        Name = e.Name,
                        DisplayName = e.DisplayName,
                        Bet = amount
                    });
                }
            }

            if (rejectedLate || rejectedDuplicate)
            {
                await TryRefundAsync(new PendingRefund($"heist:reject:{Guid.NewGuid():N}", e.Name, amount));
                var msg = rejectedLate
                    ? await gameSettingsService.GetStringSetting(GAMENAME, GAMEFINISHING, "you can not join the heist now.")
                    : await gameSettingsService.GetStringSetting(GAMENAME, ALREADYJOINED, "you have already joined the heist.");
                await ServiceBackbone.ResponseWithMessage(e, msg);
                return CommandResult.SkipCooldown("Heist entry rejected");
            }

            if (startedNewGame)
            {
                try
                {
                    var joinTime = await gameSettingsService.GetIntSetting(GAMENAME, JOINTIME, 300);
                    JoinTimer = timeProvider.CreateTimer(JoinTimerCallback, this, TimeSpan.FromSeconds(joinTime), TimeSpan.FromSeconds(joinTime));
                }
                catch
                {
                    List<Participant> toRefund = [];
                    lock (_stateLock)
                    {
                        if (_roundId == startedRoundId && GameState == State.Running)
                        {
                            toRefund = [.. Entered];
                            Entered.Clear();
                            GameState = State.NotRunning;
                            JoinTimer?.Dispose();
                            JoinTimer = null;
                        }
                    }
                    foreach (var participant in toRefund)
                    {
                        var key = $"heist:{startedRoundId}:{participant.Name.ToLowerInvariant()}";
                        await TryRefundAsync(new PendingRefund(key, participant.Name, participant.Bet));
                    }
                    throw;
                }

                var message = await gameSettingsService.GetStringSetting(GAMENAME, GAMESTARTING, "{Name} is trying to get a team together for some serious heist business! use \"!{Command} AMOUNT/ALL/MAX\" to join!");
                message = message
                    .Replace("{Command}", e.Command, StringComparison.OrdinalIgnoreCase)
                    .Replace("{Name}", e.DisplayName, StringComparison.OrdinalIgnoreCase);
                await ServiceBackbone.SendChatMessage(message); //GAMESTARTING

                // Trigger default command event for heist started
                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                    "heist",
                    DefaultCommandEventTypes.HeistStarted,
                    e,
                    new Dictionary<string, string>
                    {
                        { "BetAmount", amount.ToString("N0") }
                    });
            }
            return CommandResult.Ok();
        }

        private async Task SendInvalidArgsMessage(CommandEventArgs e, string command)
        {
            var message = await gameSettingsService.GetStringSetting(GAMENAME, INVALIDARGS, "To Enter/Start a heist do !{Command} AMOUNT/ALL/MAX/%");
            message = message.Replace("{Command}", command, StringComparison.OrdinalIgnoreCase);
            await ServiceBackbone.ResponseWithMessage(e, message); //INVALIDARGS
        }

        private async void JoinTimerCallback(object? state)
        {
            try
            {
                if (state == null)
                {
                    logger.LogError("State was null, state should never be null!");
                    return;
                }

                var heist = (Heist)state;
                await heist.RunStory();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in Heist JoinTimerCallback");
            }
        }

        private async Task RunStory()
        {
            lock (_stateLock)
            {
                if (GameState != State.Running) return;
                GameState = State.Finishing;
            }
            JoinTimer?.Dispose();
            try
            {
                while (CurrentStoryPart <= 3)
                {
                    switch (CurrentStoryPart)
                    {
                        case 0:
                            CalculateResult();
                            var stageOne = await gameSettingsService.GetStringSetting(GAMENAME, STAGEONE, "The chat gets ready to steal some points!");
                            stageOne = ReplaceStageMessages(stageOne);
                            await ServiceBackbone.SendChatMessage(stageOne); //STAGEONE
                            CurrentStoryPart++;
                            break;

                        case 1:
                            var stageTwo = await gameSettingsService.GetStringSetting(GAMENAME, STAGETWO, "Everyone attempts to sneak by the troll guarding the points, but the troll is on high alert! Who will get caught?");
                            stageTwo = ReplaceStageMessages(stageTwo);
                            await ServiceBackbone.SendChatMessage(stageTwo); //STAGETWO
                            CurrentStoryPart++;
                            break;

                        case 2:
                            if (Caught.Count > 0)
                            {
                                var stageThree = await gameSettingsService.GetStringSetting(GAMENAME, STAGETHREE, "Look out! The troll captured {Caught}");
                                stageThree = ReplaceStageMessages(stageThree);
                                await ServiceBackbone.SendChatMessage(stageThree); //STAGETHREE
                            }
                            CurrentStoryPart++;
                            break;

                        case 3:
                            if (Survivors.Count > 0)
                            {
                                var stageFour = await gameSettingsService.GetStringSetting(GAMENAME, STAGEFOUR, "{Survivors} managed to sneak past the troll and grab some of those precious points!");
                                stageFour = ReplaceStageMessages(stageFour);
                                await ServiceBackbone.SendChatMessage(stageFour); //STAGEFOUR
                            }
                            CurrentStoryPart++;
                            break;
                    }
                    tools.Sleep(5000);
                }
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed finishing heist");
                await EndHeist();
                return;
            }
            await EndHeist();
        }

        private string ReplaceStageMessages(string message)
        {
            return message
                .Replace("{Caught}", GetCaughtNames(), StringComparison.OrdinalIgnoreCase)
                .Replace("{Survivors}", GetWinnerNames(), StringComparison.OrdinalIgnoreCase);
        }

        private async Task EndHeist()
        {
            try
            {
                var maxlength = 0;
                var payouts = new List<string>();
                foreach (var participant in Survivors)
                {
                    var winMultiplier = MaxBetSettings.ClampPayoutMultiplier(
                        await gameSettingsService.GetDoubleSetting(GAMENAME, WIN_MULTIPLIER, 1.5), 1d);
                    var pay = Convert.ToInt64(participant.Bet * winMultiplier);
                    await pointsSystem.AddPointsByUsernameAndGame(participant.Name, ModuleName, participant.Bet + pay);
                    var formattedName = string.Format("{0} ({1})", participant.DisplayName, (participant.Bet + pay).ToString("N0"));
                    maxlength += formattedName.Length;
                    payouts.Add(formattedName);
                }

                // Trigger individual heist events for survivors and caught
                await TriggerIndividualHeistEvents();

                if (payouts.Count == 0)
                {
                    var message = await gameSettingsService.GetStringSetting(GAMENAME, NOONEWON, "The heist ended! There are no survivors.");
                    await ServiceBackbone.SendChatMessage(message); //NOONEWON
                }
                else if (maxlength + 14 > 512)
                {
                    var message = await gameSettingsService.GetStringSetting(GAMENAME, NAMESTOLONG, "The heist ended with {SurvivorsCount} survivor(s) and {CaughtCount} death(s).");
                    message = message
                        .Replace("{SurvivorsCount}", Survivors.Count.ToString(), StringComparison.OrdinalIgnoreCase)
                        .Replace("{CaughtCount}", Caught.Count.ToString(), StringComparison.OrdinalIgnoreCase);
                    await ServiceBackbone.SendChatMessage(message); //HEISTENDEDWITHBOTH
                }
                else
                {
                    var message = await gameSettingsService.GetStringSetting(GAMENAME, SURVIVORS, "The heist ended! Survivors are: {Payouts}.");
                    message = message.Replace("{Payouts}", string.Join(", ", payouts), StringComparison.OrdinalIgnoreCase);
                    await ServiceBackbone.SendChatMessage(message); //HEISTENDED
                }

                // Trigger heist ended event
                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                    "heist",
                    DefaultCommandEventTypes.HeistEnded,
                    new CommandEventArgs { Name = ServiceBackbone.BroadcasterName, DisplayName = ServiceBackbone.BroadcasterName, UserId = "" },
                    new Dictionary<string, string>
                    {
                        { "TotalParticipants", Entered.Count.ToString() },
                        { "TotalSurvivors", Survivors.Count.ToString() },
                        { "TotalCaught", Caught.Count.ToString() }
                    });

                await CleanUp();
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed Ending heist");
                await CleanUp();
            }
        }

        private async Task CleanUp()
        {
            try
            {
                lock (_stateLock)
                {
                    Entered.Clear();
                    Survivors.Clear();
                    Caught.Clear();
                    GameState = State.NotRunning;
                    CurrentStoryPart = 0;
                }
                var cooldown = await gameSettingsService.GetIntSetting(GAMENAME, COOLDOWN, 300);
                await CommandHandler.AddGlobalCooldown(CommandName, cooldown);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed Cleaning heist");
            }
        }

        private string GetWinnerNames()
        {
            return string.Join(", ", Survivors.Select(x => x.DisplayName));
        }

        private string GetCaughtNames()
        {
            return string.Join(", ", Caught.Select(x => x.DisplayName));
        }

        private void CalculateResult()
        {
            foreach (var participant in Entered)
            {
                var result = tools.RandomRange(1, 100);
                if (result > 40)
                {
                    Survivors.Add(participant);
                }
                else
                {
                    Caught.Add(participant);
                }
            }
        }

        private async Task TriggerIndividualHeistEvents()
        {
            // Trigger events for each survivor
            foreach (var survivor in Survivors)
            {
                var winMultiplier = MaxBetSettings.ClampPayoutMultiplier(
                    await gameSettingsService.GetDoubleSetting(GAMENAME, WIN_MULTIPLIER, 1.5), 1d);
                var winnings = Convert.ToInt64(survivor.Bet * winMultiplier);

                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                    "heist",
                    DefaultCommandEventTypes.HeistUserSurvived,
                    new CommandEventArgs 
                    { 
                        Name = survivor.Name, 
                        DisplayName = survivor.DisplayName,
                        UserId = "" // We don't have UserId in Participant, service will handle this
                    },
                    new Dictionary<string, string>
                    {
                        { "BetAmount", survivor.Bet.ToString("N0") },
                        { "WinAmount", winnings.ToString("N0") },
                        { "TotalPayout", (survivor.Bet + winnings).ToString("N0") },
                        { "TotalParticipants", Entered.Count.ToString() },
                        { "TotalSurvivors", Survivors.Count.ToString() },
                        { "TotalCaught", Caught.Count.ToString() }
                    });
            }

            // Trigger events for each caught participant
            foreach (var caught in Caught)
            {
                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(
                    "heist",
                    DefaultCommandEventTypes.HeistUserCaught,
                    new CommandEventArgs 
                    { 
                        Name = caught.Name, 
                        DisplayName = caught.DisplayName,
                        UserId = "" 
                    },
                    new Dictionary<string, string>
                    {
                        { "LostAmount", caught.Bet.ToString("N0") },
                        { "TotalParticipants", Entered.Count.ToString() },
                        { "TotalSurvivors", Survivors.Count.ToString() },
                        { "TotalCaught", Caught.Count.ToString() }
                    });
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
