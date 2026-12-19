using PenguinTwitchBot.Database.Bot.Models.Giveaway;
using System.Collections.Generic;

namespace PenguinTwitchBot.Bot.Commands.Features
{
    public sealed record GiveawayRefundResult(int RefundedViewers, long RefundedPoints, IReadOnlyList<string> FailedUsernames);

    public interface IGiveawayFeature
    {
        Task<string> GetPrize();
        bool IsClosed();
        Task<int> GetEntrantsCount();
        Task<int> GetEntriesCount();
        Task<IEnumerable<GiveawayExclusion>> GetAllExclusions();
        Task AddExclusion(GiveawayExclusion exclusion);
        Task DeleteExclusion(GiveawayExclusion exclusion);
        Task<string> GetImageUrl();
        Task<string> GetPrizeTier();
        Task<string> GetPrizeAdditionalDetails();
        Task SetPrizeAdditionalDetails(string? arg);
        Task<string> GetRules();
        Task SetRules(string value);
        Task<string> GetCooldowns();
        Task SetCooldowns(string value);
        Task<string> GetTerms();
        Task SetTerms(string value);
        Task<string> GetPassiveEarnings();
        Task SetPassiveEarnings(string value);
        Task<bool> GetMonteCarloFairnessEnabled();
        Task SetMonteCarloFairnessEnabled(bool enabled);
        Task<GiveawayFairnessReport?> RunMonteCarloFairnessReport(int? iterations = null);
        Task<IReadOnlyList<GiveawayFairnessReport>> GetMonteCarloFairnessReports();
        Task SetPrizeTier(string? arg);
        Task SetPrize(string arg);
        Task SetImageUrl(string? arg);
        Task Open();
        Task Close();
        Task Reset();
        Task<GiveawayRefundResult> CloseAndRefund();
        Task Draw();
        Task<List<GiveawayWinner>> PastWinners();
        Task<List<GiveawayWinner>> GetPastWinnersOrThrowAsync();
        Task UpdateWinner(GiveawayWinner winner);
        Task<Result<string>> Enter(string sender, string amount, bool fromUi);
        Task<Result<string>> EnterByUserId(string userId, string amount, bool fromUi);
        Task<long> GetEntriesCountByUserId(string userId);
        Task<int> GetPointsPerEntry();
        Task SetPointsPerEntry(int value);
    }
}
