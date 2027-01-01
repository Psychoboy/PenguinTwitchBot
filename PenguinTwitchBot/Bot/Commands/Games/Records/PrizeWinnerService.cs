using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Commands.Games.Records;

public static class PrizeGames
{
    public const string Wheel = "wheel";
    public const string UfoClaw = "ufoclaw";

    public static bool IsKnown(string game) => game is Wheel or UfoClaw;
}

public interface IPrizeWinnerService
{
    /// <summary>Saves a result. Never throws, so a failed save can't stop a game.</summary>
    Task RecordAsync(PrizeWinner winner);

    Task<(List<PrizeWinner> Items, int Total)> GetAsync(string game, string? search, int page, int pageSize);
    Task ClearAsync(string game);
}

public sealed class PrizeWinnerService(IServiceScopeFactory scopeFactory, ILogger<PrizeWinnerService> logger) : IPrizeWinnerService
{
    public async Task RecordAsync(PrizeWinner winner)
    {
        try
        {
            winner.Id = Guid.CreateVersion7();
            winner.SourceName = Limit(winner.SourceName, 255);
            winner.Label = Limit(winner.Label, 500);
            winner.Value = Limit(winner.Value, 500);
            if (string.IsNullOrWhiteSpace(winner.UserId)) winner.UserId = null;
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await db.PrizeWinners.AddAsync(winner);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not save the {Game} winner", winner.Game);
        }
    }

    public async Task<(List<PrizeWinner> Items, int Total)> GetAsync(string game, string? search, int page, int pageSize)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var rows = db.PrizeWinners.Find(x => x.Game == game).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            rows = rows.Where(x => x.Label.ToLower().Contains(text) || x.SourceName.ToLower().Contains(text) ||
                (x.Username != null && x.Username.ToLower().Contains(text)));
        }
        var total = await rows.CountAsync();
        var items = await rows.OrderByDescending(x => x.WonAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return (items, total);
    }

    public async Task ClearAsync(string game)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await db.PrizeWinners.Find(x => x.Game == game).ExecuteDeleteAsync();
    }

    private static string Limit(string? value, int length) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Length <= length ? value : value[..length];
}
