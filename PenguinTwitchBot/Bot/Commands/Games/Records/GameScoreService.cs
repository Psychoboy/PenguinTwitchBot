using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Games.Records;

public sealed record GameScoreEntry(
    string Game,
    CommandEventArgs Player,
    int Score,
    bool IsWin,
    bool IsBullseye = false,
    int? Placement = null,
    double? TimeSeconds = null,
    string? RoundId = null);

public sealed record GameLeader(int Rank, string UserId, string Name, int BestScore, double? BestTime, int Wins, int Plays);

public interface IGameScoreService
{
    event Func<GameScore, Task>? ScoreRecorded;

    /// <summary>Saves a finished play. Never throws, so a failed save can't stop a game.</summary>
    Task RecordAsync(GameScoreEntry entry);

    Task<List<GameLeader>> GetLeadersAsync(ScoredGame game, DateTime? fromUtc, string sort, int count, DateTime? toUtc = null);
    Task<List<(ScoredGame Game, GameLeader Stats)>> GetPlayerStatsAsync(string userId);
    Task<int> ClearAsync(ScoredGame game);
}

public sealed class GameScoreService(
    IServiceScopeFactory scopeFactory,
    IDefaultCommandTriggerService triggers,
    IDisplayNameResolver names,
    ILogger<GameScoreService> logger,
    TimeProvider? timeProvider = null) : IGameScoreService
{
    public const string CommandName = "gamestats";

    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _recordLock = new(1, 1);

    public event Func<GameScore, Task>? ScoreRecorded;

    public async Task RecordAsync(GameScoreEntry entry)
    {
        if (entry.Player.IsTest || string.IsNullOrWhiteSpace(entry.Player.UserId) || ScoredGames.Find(entry.Game) is not { } game) return;

        try
        {
            GameScore row;
            string previousBest, previousRecord;
            await _recordLock.WaitAsync();
            try
            {
                (row, previousBest, previousRecord) = await SaveAsync(game, entry);
            }
            finally { _recordLock.Release(); }

            if (ScoreRecorded is { } recorded) await recorded(row);
            if (row.IsPersonalBest) await TriggerAsync(DefaultCommandEventTypes.GamePersonalBest, game, entry, previousBest);
            if (row.IsChannelRecord) await TriggerAsync(DefaultCommandEventTypes.GameChannelRecord, game, entry, previousRecord);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not save the {Game} score for {UserId}", game.Key, entry.Player.UserId);
        }
    }

    private async Task<(GameScore Row, string PreviousBest, string PreviousRecord)> SaveAsync(ScoredGame game, GameScoreEntry entry)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var row = new GameScore
        {
            Id = Guid.CreateVersion7(),
            Game = game.Key,
            UserId = entry.Player.UserId,
            Username = entry.Player.Name,
            Score = entry.Score,
            IsWin = entry.IsWin,
            IsBullseye = entry.IsBullseye,
            Placement = entry.Placement,
            TimeSeconds = entry.TimeSeconds > 0 ? entry.TimeSeconds : null,
            RoundId = entry.RoundId,
            PlayedAtUtc = _clock.GetUtcNow().UtcDateTime
        };

        string previousBest = string.Empty, previousRecord = string.Empty;
        var everyone = db.GameScores.Find(x => x.Game == game.Key);
        var mine = everyone.Where(x => x.UserId == row.UserId);
        if (game.Record == ScoreRecordKind.Time && row.TimeSeconds is { } time)
        {
            var best = await mine.MinAsync(x => x.TimeSeconds);
            var record = await everyone.MinAsync(x => x.TimeSeconds);
            row.IsPersonalBest = time < best;
            row.IsChannelRecord = time < record;
            previousBest = ScoredGames.FormatValue(game, 0, best);
            previousRecord = ScoredGames.FormatValue(game, 0, record);
        }
        else if (game.Record == ScoreRecordKind.Score && row.Score > 0)
        {
            var best = await mine.MaxAsync(x => (int?)x.Score);
            var record = await everyone.MaxAsync(x => (int?)x.Score);
            row.IsPersonalBest = row.Score > best;
            row.IsChannelRecord = row.Score > record;
            previousBest = (best ?? 0).ToString(CultureInfo.InvariantCulture);
            previousRecord = (record ?? 0).ToString(CultureInfo.InvariantCulture);
        }

        await db.GameScores.AddAsync(row);
        await db.SaveChangesAsync();
        return (row, previousBest, previousRecord);
    }

    private Task TriggerAsync(string eventType, ScoredGame game, GameScoreEntry entry, string previous) =>
        triggers.TriggerDefaultCommandEventAsync(CommandName, eventType, entry.Player, new Dictionary<string, string>
        {
            ["Game"] = game.Name,
            ["Score"] = game.Record == ScoreRecordKind.Time
                ? ScoredGames.FormatValue(game, 0, entry.TimeSeconds)
                : entry.Score.ToString(CultureInfo.InvariantCulture),
            ["PreviousScore"] = previous,
            ["User"] = entry.Player.Name,
            ["DisplayName"] = entry.Player.DisplayName,
            ["UserId"] = entry.Player.UserId
        });

    public async Task<List<GameLeader>> GetLeadersAsync(ScoredGame game, DateTime? fromUtc, string sort, int count, DateTime? toUtc = null)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var players = db.GameScores.Find(x => x.Game == game.Key)
            .Where(x => (fromUtc == null || x.PlayedAtUtc >= fromUtc) && (toUtc == null || x.PlayedAtUtc <= toUtc))
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Username = g.Max(x => x.Username),
                BestScore = g.Max(x => x.Score),
                BestTime = g.Min(x => x.TimeSeconds),
                Wins = g.Count(x => x.IsWin),
                Plays = g.Count()
            });

        var byBest = string.Equals(sort, "best", StringComparison.OrdinalIgnoreCase);
        if (byBest && game.Record == ScoreRecordKind.Time) players = players.Where(x => x.BestTime != null);
        var ordered = sort.ToLowerInvariant() switch
        {
            "plays" => players.OrderByDescending(x => x.Plays).ThenByDescending(x => x.Wins),
            "best" when game.Record == ScoreRecordKind.Time => players.OrderBy(x => x.BestTime).ThenBy(x => x.Plays),
            "best" when game.Record == ScoreRecordKind.Score => players.OrderByDescending(x => x.BestScore).ThenByDescending(x => x.Wins),
            _ => players.OrderByDescending(x => x.Wins).ThenBy(x => x.Plays)
        };
        var rows = await ordered.ThenBy(x => x.UserId).Take(Math.Clamp(count, 1, 100)).ToListAsync();

        var displayNames = await names.ByUserIdsAsync(rows.Select(x => x.UserId));
        return [.. rows.Select((x, index) =>
            new GameLeader(index + 1, x.UserId, displayNames.Get(x.UserId, x.Username), x.BestScore, x.BestTime, x.Wins, x.Plays))];
    }

    public async Task<List<(ScoredGame Game, GameLeader Stats)>> GetPlayerStatsAsync(string userId)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var rows = await db.GameScores.Find(x => x.UserId == userId)
            .GroupBy(x => x.Game)
            .Select(g => new
            {
                Game = g.Key,
                BestScore = g.Max(x => x.Score),
                BestTime = g.Min(x => x.TimeSeconds),
                Wins = g.Count(x => x.IsWin),
                Plays = g.Count()
            })
            .ToListAsync();
        return [.. rows
            .Select(x => (Game: ScoredGames.Find(x.Game), Stats: new GameLeader(0, userId, string.Empty, x.BestScore, x.BestTime, x.Wins, x.Plays)))
            .Where(x => x.Game != null)
            .Select(x => (x.Game!, x.Stats))
            .OrderByDescending(x => x.Stats.Plays)];
    }

    public async Task<int> ClearAsync(ScoredGame game)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        return await db.GameScores.Find(x => x.Game == game.Key).ExecuteDeleteAsync();
    }
}
