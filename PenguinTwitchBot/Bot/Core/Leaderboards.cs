using PenguinTwitchBot.Services;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Database.Bot.Models.Metrics;
using PenguinTwitchBot.Database.Bot.Models.Points;
using LinqToDB.EntityFrameworkCore;

namespace PenguinTwitchBot.Bot.Core
{
    public class Leaderboards
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IDisplayNameResolver? _displayNameResolver;

        public Leaderboards(IServiceScopeFactory scopeFactory, IDisplayNameResolver? displayNameResolver = null)
        {
            _scopeFactory = scopeFactory;
            _displayNameResolver = displayNameResolver;
        }
        public async Task<PagedDataResponse<SongRequestHistoryWithRank>> GetSongs(int numberOfMonths, PaginationFilter filter)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var validFilter = new PaginationFilter(filter.Page, filter.Count);
            var pagedData = await unitOfWork.SongRequestHistory.QuerySongRequestHistoryLimitedByMonths(
                numberOfMonths: numberOfMonths,
                offset: (validFilter.Page) * filter.Count,
                limit: filter.Count
                );
            // This count must remain semantically aligned with QuerySongRequestHistoryLimitedByMonths,
            // which groups by SongId and returns one row per distinct song.
            var totalRecords = await unitOfWork.SongRequestHistory.CountDistinctSongsLimitedByMonths(numberOfMonths);
            return new PagedDataResponse<SongRequestHistoryWithRank>
            {
                Data = pagedData,
                TotalItems = totalRecords
            };
        }

        //public async Task<PagedDataResponse<LeaderPosition>> GetTickets(PaginationFilter filter)
        //{
        //    await using var scope = _scopeFactory.CreateAsyncScope();
        //    var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        //    var validFilter = new PaginationFilter(filter.Page, filter.Count);
        //    var pagedData = await unitOfWork.ViewerTicketsWithRank.GetAsync(
        //        filter: string.IsNullOrWhiteSpace(filter.Filter) ? null : x => x.Username.Contains(filter.Filter),
        //        orderBy: a => a.OrderBy(b => b.Ranking),
        //        offset: (validFilter.Page) * filter.Count,
        //        limit: filter.Count
        //        );

        //    var totalRecords = 0;
        //    if (string.IsNullOrWhiteSpace(filter.Filter))
        //    {
        //        totalRecords = await unitOfWork.ViewerTickets.CountAsync();
        //    }
        //    else
        //    {
        //        totalRecords = await unitOfWork.ViewerTickets.Find(x => x.Username.Contains(filter.Filter)).CountAsync();
        //    }

        //    return new PagedDataResponse<LeaderPosition>
        //    {
        //        Data = pagedData.Select(x => new LeaderPosition { Rank = x.Ranking, Amount = x.Points, Name = x.Username }).ToList(),
        //        TotalItems = totalRecords
        //    };
        //}

        public async Task<PagedDataResponse<LeaderPosition>> GetLoudest(PaginationFilter filter)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var validFilter = new PaginationFilter(filter.Page, filter.Count);
            var term = filter.Filter?.Trim().ToLowerInvariant() ?? string.Empty;
            var nameMatches = unitOfWork.Viewers.Find(v => v.DisplayName.ToLower().Contains(term)).Select(v => v.UserId);
            var pagedData = await unitOfWork.ViewerMessageCounts.GetRankedMessageCounts(
                filter: term.Length == 0 ? null : x => (x.Username.Contains(term) || nameMatches.Contains(x.UserId)),
                offset: (validFilter.Page) * filter.Count,
                limit: filter.Count
                ).ToListAsyncLinqToDB();

            var totalRecords = 0;
            if (term.Length == 0)
            {
                totalRecords = await unitOfWork.ViewerMessageCounts.Find(x => x.banned == false).CountAsync();
            }
            else
            {
                totalRecords = await unitOfWork.ViewerMessageCounts.Find(x => x.banned == false && (x.Username.Contains(term) || nameMatches.Contains(x.UserId))).CountAsync();
            }

            return new PagedDataResponse<LeaderPosition>
            {
                Data = await _displayNameResolver.WithDisplayNamesAsync(pagedData.Select(x => new LeaderPosition { Rank = x.Ranking, Amount = x.MessageCount, UserId = x.UserId, Name = x.Username }).ToList()),
                TotalItems = totalRecords
            };
        }

        public async Task<PagedDataResponse<LeaderPosition>> GetTime(PaginationFilter filter)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var validFilter = new PaginationFilter(filter.Page, filter.Count);
            var term = filter.Filter?.Trim().ToLowerInvariant() ?? string.Empty;
            var nameMatches = unitOfWork.Viewers.Find(v => v.DisplayName.ToLower().Contains(term)).Select(v => v.UserId);
            var pagedData = await unitOfWork.ViewersTime.GetRankedTime(
                filter: term.Length == 0 ? null : x => (x.Username.Contains(term) || nameMatches.Contains(x.UserId)),
                offset: (validFilter.Page) * filter.Count,
                limit: filter.Count
                ).ToListAsyncLinqToDB();
            var totalRecords = 0;
            if (term.Length == 0)
            {
                totalRecords = await unitOfWork.ViewersTime.Find(x => x.banned == false).CountAsync();
            }
            else
            {
                totalRecords = await unitOfWork.ViewersTime.Find(x => x.banned == false && (x.Username.Contains(term) || nameMatches.Contains(x.UserId))).CountAsync();
            }

            return new PagedDataResponse<LeaderPosition>
            {
                Data = await _displayNameResolver.WithDisplayNamesAsync(pagedData.Select(x => new LeaderPosition { Rank = x.Ranking, Amount = x.Time, UserId = x.UserId, Name = x.Username }).ToList()),
                TotalItems = totalRecords
            };
        }
    }
}
