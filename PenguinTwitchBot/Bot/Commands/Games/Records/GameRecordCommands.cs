using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;

namespace PenguinTwitchBot.Bot.Commands.Games.Records;

public sealed class GameRecordCommands(
    IServiceBackbone serviceBackbone,
    ICommandHandler commandHandler,
    Application.Notifications.IPenguinDispatcher dispatcher,
    IGameScoreService scores,
    IGameNightService gameNights)
    : BaseCommandService(serviceBackbone, commandHandler, Module, dispatcher), IHostedService
{
    private const string Module = "GameRecords";

    public Task StartAsync(CancellationToken cancellationToken) => Register();
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public override async Task Register()
    {
        await RegisterDefaultCommand(GameScoreService.CommandName, this, Module, userCooldown: 5,
            description: "Your best scores, wins and plays in the overlay games.");
        await RegisterDefaultCommand("gametop", this, Module, globalCoolDown: 5,
            description: "The best players of an overlay game.");
        await RegisterDefaultCommand(GameNightService.CommandName, this, Module, globalCoolDown: 5,
            description: "Game night standings. Moderators can add start or end.");
    }

    public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
    {
        var message = CommandHandler.GetCommandDefaultName(e.Command) switch
        {
            GameScoreService.CommandName => await StatsAsync(e),
            "gametop" => await TopAsync(e),
            GameNightService.CommandName => await GameNightAsync(e),
            _ => null
        };
        if (message == null) return CommandResult.NoOp();
        await RespondWithMessage(e, message);
        return CommandResult.Ok();
    }

    private async Task<string> StatsAsync(CommandEventArgs e)
    {
        var stats = await scores.GetPlayerStatsAsync(e.UserId);
        if (string.IsNullOrWhiteSpace(e.Arg))
        {
            return stats.Count == 0
                ? "you haven't played any overlay games yet."
                : $"you've won {stats.Sum(x => x.Stats.Wins):N0} of {stats.Sum(x => x.Stats.Plays):N0} plays. " +
                  string.Join(" | ", stats.Take(5).Select(x => $"{x.Game.Name}: {Describe(x.Game, x.Stats)}"));
        }

        if (ScoredGames.Find(e.Arg) is not { } game) return UnknownGame();
        var mine = stats.FirstOrDefault(x => x.Game == game).Stats;
        if (mine == null) return $"you haven't played {game.Name} yet.";
        var leader = (await scores.GetLeadersAsync(game, null, "best", 1)).FirstOrDefault();
        var record = leader == null || game.Record == ScoreRecordKind.None
            ? string.Empty
            : $" Channel record: {ScoredGames.FormatValue(game, leader.BestScore, leader.BestTime)} by {leader.Name}.";
        return $"{game.Name}: {Describe(game, mine)}, {mine.Plays:N0} plays.{record}";
    }

    private async Task<string> TopAsync(CommandEventArgs e)
    {
        if (ScoredGames.Find(e.Arg) is not { } game) return UnknownGame();
        var leaders = await scores.GetLeadersAsync(game, null, "best", 5);
        return leaders.Count == 0
            ? $"nobody has played {game.Name} yet."
            : $"{game.Name} top {leaders.Count}: " + string.Join(", ", leaders.Select(x =>
                $"{x.Rank}. {x.Name} ({(game.Record == ScoreRecordKind.None ? Wins(x.Wins) : ScoredGames.FormatValue(game, x.BestScore, x.BestTime))})"));
    }

    private async Task<string?> GameNightAsync(CommandEventArgs e)
    {
        var action = e.Args.FirstOrDefault()?.ToLowerInvariant();
        if (action is "start" or "end" && e.MeetsRank(Rank.Moderator))
        {
            try
            {
                if (action == "start")
                {
                    var night = await gameNights.StartAsync(string.Join(' ', e.Args.Skip(1)), null, null);
                    return $"{night.Name} has started! Play the games to climb the standings.";
                }
                return DescribeStandings("Game night is over!", (await gameNights.EndAsync()).Standings);
            }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        var current = await gameNights.GetCurrentAsync();
        return current == null ? "no game night is running." : DescribeStandings($"{current.Name}:", current.Standings);
    }

    private static string DescribeStandings(string heading, IReadOnlyList<GameNightPlayer> standings) =>
        standings.Count == 0
            ? $"{heading} nobody has scored yet."
            : $"{heading} {string.Join(", ", standings.Take(5).Select(x => $"{x.Place}. {x.Name} ({x.Points} pts)"))}";

    private static string Describe(ScoredGame game, GameLeader stats) => game.Record == ScoreRecordKind.None
        ? Wins(stats.Wins)
        : $"best {ScoredGames.FormatValue(game, stats.BestScore, stats.BestTime)}{(game.Record == ScoreRecordKind.Time ? "" : $", {Wins(stats.Wins)}")}";

    private static string Wins(int wins) => wins == 1 ? "1 win" : $"{wins:N0} wins";

    private static string UnknownGame() => $"pick a game: {string.Join(", ", ScoredGames.All.Select(x => x.Key))}.";
}
