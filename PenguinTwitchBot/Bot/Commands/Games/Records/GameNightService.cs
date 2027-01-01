using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Games.Records;

public sealed record GameNightPlayer(int Place, string UserId, string Name, int Points, int Rounds, int RoundWins);

public sealed record GameNightView(
    Guid Id, string Name, IReadOnlyList<string> Games, IReadOnlyList<int> PlacePoints,
    DateTime StartedAtUtc, DateTime? EndedAtUtc, int Rounds, IReadOnlyList<GameNightPlayer> Standings);

public interface IGameNightService
{
    Task<GameNightView> StartAsync(string? name, IReadOnlyList<string>? games, IReadOnlyList<int>? placePoints);
    Task<GameNightView> EndAsync();
    Task<GameNightView?> GetCurrentAsync();
    Task<List<GameNightView>> GetHistoryAsync(int count);
    Task DeleteAsync(Guid id);
}

public sealed class GameNightService(
    IServiceScopeFactory scopeFactory,
    IGameScoreService scores,
    IDefaultCommandTriggerService triggers,
    IDisplayNameResolver names,
    IWebSocketMessenger messenger,
    ILogger<GameNightService> logger) : IGameNightService, IHostedService
{
    public const string CommandName = "gamenight";
    public const int MaxPlacePoints = 1000;
    public static readonly IReadOnlyList<int> DefaultPlacePoints = [10, 7, 5, 3, 1];

    private readonly SemaphoreSlim _lock = new(1, 1);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        scores.ScoreRecorded += OnScoreRecordedAsync;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        scores.ScoreRecorded -= OnScoreRecordedAsync;
        return Task.CompletedTask;
    }

    public async Task<GameNightView> StartAsync(string? name, IReadOnlyList<string>? games, IReadOnlyList<int>? placePoints)
    {
        var keys = games is { Count: > 0 }
            ? games.Select(x => ScoredGames.RoundGames.FirstOrDefault(game => game.Key == x)?.Key
                ?? throw new InvalidOperationException($"'{x}' can't be part of a game night.")).Distinct().ToList()
            : ScoredGames.RoundGames.Select(x => x.Key).ToList();
        var points = placePoints is { Count: > 0 } ? placePoints : DefaultPlacePoints;
        if (points.Count > 20 || points.Any(x => x is < 0 or > MaxPlacePoints))
            throw new InvalidOperationException($"Use up to 20 places, each worth 0 to {MaxPlacePoints} points.");

        await _lock.WaitAsync();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            if (await db.GameNights.Find(x => x.EndedAtUtc == null).AnyAsync())
                throw new InvalidOperationException("A game night is already running.");
            var trimmed = name?.Trim() ?? string.Empty;
            await db.GameNights.AddAsync(new GameNight
            {
                Id = Guid.CreateVersion7(),
                Name = trimmed.Length == 0 ? "Game Night" : trimmed.Length > 100 ? trimmed[..100] : trimmed,
                Games = string.Join(',', keys),
                PlacePoints = string.Join(',', points),
                StartedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        finally { _lock.Release(); }

        await BroadcastAsync();
        return (await GetCurrentAsync())!;
    }

    public async Task<GameNightView> EndAsync()
    {
        GameNightView view;
        await _lock.WaitAsync();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var night = await db.GameNights.Find(x => x.EndedAtUtc == null).FirstOrDefaultAsync()
                ?? throw new InvalidOperationException("No game night is running.");
            night.EndedAtUtc = DateTime.UtcNow;
            view = await BuildLiveAsync(db, night);
            await db.GameNightStandings.AddRangeAsync(view.Standings.Select(x => new GameNightStanding
            {
                Id = Guid.CreateVersion7(),
                GameNightId = night.Id,
                Place = x.Place,
                UserId = x.UserId,
                Username = x.Name,
                Points = x.Points,
                Rounds = x.Rounds,
                RoundWins = x.RoundWins
            }));
            db.GameNights.Update(night);
            await db.SaveChangesAsync();
        }
        finally { _lock.Release(); }

        await BroadcastAsync();
        var winners = view.Standings.Where(x => x.Place == 1).ToList();
        var eventArgs = new CommandEventArgs
        {
            Command = CommandName,
            UserId = winners.Count == 1 ? winners[0].UserId : string.Empty,
            Name = winners.Count == 1 ? winners[0].Name : "system",
            DisplayName = winners.Count == 1 ? winners[0].Name : "System"
        };
        await triggers.TriggerDefaultCommandEventAsync(CommandName, DefaultCommandEventTypes.GameNightEnded, eventArgs, new Dictionary<string, string>
        {
            ["GameNight"] = view.Name,
            ["Winners"] = string.Join(", ", winners.Select(x => x.Name)),
            ["Points"] = (winners.FirstOrDefault()?.Points ?? 0).ToString(CultureInfo.InvariantCulture),
            ["Rounds"] = view.Rounds.ToString(CultureInfo.InvariantCulture),
            ["PlayerCount"] = view.Standings.Count.ToString(CultureInfo.InvariantCulture),
            ["Standings"] = string.Join(", ", view.Standings.Take(5).Select(x => $"{x.Place}. {x.Name} ({x.Points})"))
        });
        return view;
    }

    public async Task<GameNightView?> GetCurrentAsync()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var night = await db.GameNights.Find(x => x.EndedAtUtc == null).AsNoTracking().FirstOrDefaultAsync();
        return night == null ? null : await BuildLiveAsync(db, night);
    }

    public async Task<List<GameNightView>> GetHistoryAsync(int count)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var nights = await db.GameNights.Find(x => x.EndedAtUtc != null)
            .AsNoTracking()
            .Include(x => x.Standings)
            .OrderByDescending(x => x.StartedAtUtc)
            .Take(count)
            .ToListAsync();
        var displayNames = await names.ByUserIdsAsync(nights.SelectMany(x => x.Standings).Select(x => x.UserId));
        return [.. nights.Select(night => ToView(night, night.Standings.Select(x => x.Rounds).DefaultIfEmpty().Max(), [.. night.Standings
            .OrderBy(x => x.Place).ThenBy(x => x.Username)
            .Select(x => new GameNightPlayer(x.Place, x.UserId, displayNames.Get(x.UserId, x.Username), x.Points, x.Rounds, x.RoundWins))]))];
    }

    public async Task DeleteAsync(Guid id)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await db.GameNights.Find(x => x.Id == id && x.EndedAtUtc != null).ExecuteDeleteAsync();
    }

    private async Task<GameNightView> BuildLiveAsync(IUnitOfWork db, GameNight night)
    {
        var games = night.Games.Split(',').ToList();
        var plays = await db.GameScores
            .Find(x => x.RoundId != null && games.Contains(x.Game) && x.PlayedAtUtc >= night.StartedAtUtc)
            .AsNoTracking()
            .ToListAsync();
        var standings = Rank(plays, ParsePoints(night.PlacePoints));
        var displayNames = await names.ByUserIdsAsync(standings.Select(x => x.UserId));
        return ToView(night, plays.Select(x => x.RoundId).Distinct().Count(),
            [.. standings.Select(x => x with { Name = displayNames.Get(x.UserId, x.Name) })]);
    }

    private static GameNightView ToView(GameNight night, int rounds, IReadOnlyList<GameNightPlayer> standings) =>
        new(night.Id, night.Name, night.Games.Split(','), ParsePoints(night.PlacePoints), night.StartedAtUtc, night.EndedAtUtc, rounds, standings);

    private static List<int> ParsePoints(string points) =>
        [.. points.Split(',').Select(x => int.Parse(x, CultureInfo.InvariantCulture))];

    /// <summary>Turns finishing places into points. A player's best result in a round counts, and ties share a place.</summary>
    public static List<GameNightPlayer> Rank(IEnumerable<GameScore> plays, IReadOnlyList<int> placePoints)
    {
        var results = new List<(GameScore Play, int Points, bool Won)>();
        foreach (var round in plays.Where(x => x.RoundId != null).GroupBy(x => x.RoundId))
        {
            var best = round.GroupBy(x => x.UserId)
                .Select(player => player.OrderByDescending(Standing).First())
                .ToList();
            foreach (var play in best)
            {
                var standing = Standing(play);
                var place = best.Count(other => Standing(other) > standing);
                // Missing entirely earns the taking part points, even when everyone else missed too.
                var scored = play.Placement != null || play.Score > 0;
                results.Add((play, scored ? placePoints[Math.Min(place, placePoints.Count - 1)] : placePoints[^1], scored && place == 0));
            }
        }

        var players = results.GroupBy(x => x.Play.UserId)
            .Select(x => new GameNightPlayer(0, x.Key, x.Last().Play.Username, x.Sum(r => r.Points), x.Count(), x.Count(r => r.Won)))
            .OrderByDescending(x => x.Points).ThenByDescending(x => x.RoundWins).ThenBy(x => x.Name)
            .ToList();
        return [.. players.Select(x => x with
        {
            Place = 1 + players.Count(other => other.Points > x.Points || (other.Points == x.Points && other.RoundWins > x.RoundWins))
        })];
    }

    // Races rank by finishing place. Racers knocked out in a heat have no place and rank by score below the finalists.
    private static long Standing(GameScore play) => play.Placement is { } place ? long.MaxValue - place : play.Score;

    private async Task OnScoreRecordedAsync(GameScore score)
    {
        if (score.RoundId == null) return;
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        if (await db.GameNights.Find(x => x.EndedAtUtc == null).AnyAsync()) await BroadcastAsync();
    }

    private async Task BroadcastAsync()
    {
        try
        {
            await messenger.AddToQueue(WsTopics.Overlay, "{\"type\":\"game_night_update\"}");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not update the game night overlay");
        }
    }
}
