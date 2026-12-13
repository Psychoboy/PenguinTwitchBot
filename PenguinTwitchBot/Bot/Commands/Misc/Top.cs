using PenguinTwitchBot.Services;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Repository;
using LinqToDB.EntityFrameworkCore;

namespace PenguinTwitchBot.Bot.Commands.Misc
{
    public class Top(
        ILogger<Top> logger,
        IServiceScopeFactory scopeFactory,
        IServiceBackbone serviceBackbone,
        ICommandHandler commandHandler,
        Application.Notifications.IPenguinDispatcher dispatcher,
        IPointsSystem pointsSystem,
        IFishingService fishingService,
        IGameSettingsService gameSettingsService,
        IDisplayNameResolver? displayNameResolver = null
            ) : BaseCommandService(serviceBackbone, commandHandler, "Top", dispatcher), IHostedService
    {
        public override async Task Register()
        {
            var moduleName = "Top";
            //Add so alias
            await RegisterDefaultCommand("top10", this, moduleName);
            await RegisterDefaultCommand("top5", this, moduleName);
            await RegisterDefaultCommand("toptime", this, moduleName);
            await RegisterDefaultCommand("toptickets", this, moduleName);
            await RegisterDefaultCommand("toptournaments", this, moduleName);
            //await RegisterDefaultCommand("topticket", this, moduleName); Add alias
            await RegisterDefaultCommand("loudest", this, moduleName);
            await pointsSystem.RegisterDefaultPointForGame(ModuleName);
            logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            switch (command.CommandProperties.CommandName)
            {
                case "top10":
                    await SayPointsTopN(10, GetRequestedPointTypeName(e), e);
                    break;
                case "top5":
                    await SayPointsTopN(5, GetRequestedPointTypeName(e), e);
                    break;
                case "toptime":
                    await SayTimeTopN(5);
                    break;
                case "loudest":
                    await SayLoudestTopN(10);
                    break;
                case "toptournaments":
                    await SayActiveTournamentStandingsTopN(3);
                    break;
            }
            return CommandResult.Ok();
        }

        private async Task<IReadOnlyDictionary<string, string>> NamesAsync(IEnumerable<string> userIds) =>
            displayNameResolver == null ? new Dictionary<string, string>() : await displayNameResolver.ByUserIdsAsync(userIds);

        private async Task SayActiveTournamentStandingsTopN(int topN)
        {
            var tournaments = await fishingService.GetCurrentFishingTournaments();
            var activeTournaments = tournaments
                .Where(t => t.Status == PenguinTwitchBot.Database.Bot.Models.Fishing.FishingTournamentStatus.Active)
                .ToList();

            if (activeTournaments.Count == 0)
            {
                await ServiceBackbone.SendChatMessage("No active fishing tournaments right now.");
                return;
            }

            foreach (var tournament in activeTournaments)
            {
                var standings = await fishingService.GetFishingTournamentStandings(tournament.Id, topN);
                if (standings.Count == 0)
                {
                    await ServiceBackbone.SendChatMessage($"{tournament.Name}: no catches yet.");
                    continue;
                }

                var names = string.Join(", ", standings.Select(s => $"{s.Rank}. {s.DisplayName} ({s.Score:N2})"));
                var timeRemaining = tournament.EndsAtUtc.HasValue ? $"Time remaining: {(tournament.EndsAtUtc.Value - DateTime.UtcNow).ToString(@"dd\.hh\:mm\:ss")}" : "No end time set.";
                await ServiceBackbone.SendChatMessage($"{tournament.Name} top {topN}: {names}. {timeRemaining}");
            }
        }

        private async Task SayLoudestTopN(int topN)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var loyalty = scope.ServiceProvider.GetRequiredService<ILoyaltyFeature>();
            var top = await loyalty.GetTopNLoudest(topN);
            var shown = await NamesAsync(top.Select(x => x.UserId));
            var names = string.Join(", ", top.Select(x => x.Ranking.ToString() + ". " + shown.Get(x.UserId, x.Username) + " " + x.MessageCount.ToString("N0")));
            await ServiceBackbone.SendChatMessage(string.Format("Top {0} Loudest: {1}", topN, names));
        }

        private async Task SayPointsTopN(int topN, string? requestedPointTypeName, CommandEventArgs eventArgs)
        {
            var pointType = await TopPointTypeSelection.ResolveAsync(pointsSystem, gameSettingsService, requestedPointTypeName);
            if (pointType == null)
            {
                await ServiceBackbone.ResponseWithMessage(
                    eventArgs,
                    $"Point type '{requestedPointTypeName}' was not found. Use the exact point type name or omit it for the default.");
                return;
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var top = await db.UserPoints.GetRankedPoints(pointType.Id, limit: topN).ToListAsync();
            var shown = await NamesAsync(top.Select(x => x.UserId));
            var names = string.Join(", ", top.Select(x => x.Ranking + ". " + shown.Get(x.UserId, x.Username) + " " + x.Points.ToString("N0")));
            await ServiceBackbone.SendChatMessage(string.Format("Top {0} in {1}: {2}", topN, pointType.Name, names));
        }

        private static string? GetRequestedPointTypeName(CommandEventArgs eventArgs) =>
            TopPointTypeSelection.GetRequestedPointTypeName(eventArgs.Args);

        private async Task SayTimeTopN(int topN)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var broadcasterName = ServiceBackbone.BroadcasterName;
            var botName = ServiceBackbone.BotName ?? "";
            var top = await db.ViewersTime.GetRankedTime(filter: x => !broadcasterName.Equals(x.Username) && !botName.Equals(x.Username), limit: topN).ToListAsyncLinqToDB();
            var rank = 1;
            var shown = await NamesAsync(top.Select(x => x.UserId));
            var names = string.Join(", ", top.Select(x => (rank++).ToString() + ". " + shown.Get(x.UserId, x.Username) + " " + StaticTools.ConvertToCompoundDuration(x.Time)));
            await ServiceBackbone.SendChatMessage(string.Format("Top {0} in Time: {1}", topN, names));
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting {moduledname}", "Top");
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {moduledname}", "Top");
            return Task.CompletedTask;
        }
    }
}
