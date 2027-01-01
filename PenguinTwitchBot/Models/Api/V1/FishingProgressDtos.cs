using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Models.Api.V1;

public sealed record FishingSeasonStandingDto(int Rank, string Name, string Value, string? FishName, int? Stars)
{
    public static FishingSeasonStandingDto From(FishingSeasonStanding x) =>
        new(x.Rank, x.Username, FishingSeasonBoards.Format(x.Board, x.Value), x.FishName, x.Stars);
}

public sealed record FishingSeasonDto(
    Guid Id, string Name, DateTime StartedAtUtc, DateTime EndedAtUtc, int PlayerCount, int TotalCatches, long TotalGold,
    IReadOnlyList<FishingSeasonStandingDto> Champions)
{
    public static FishingSeasonDto From(FishingSeason x) => new(
        x.Id, x.Name, x.StartedAtUtc, x.EndedAtUtc, x.PlayerCount, x.TotalCatches, x.TotalGold,
        [.. x.Standings.Where(s => s.Board == FishingSeasonBoards.Gold && s.Rank <= 3).OrderBy(s => s.Rank).Select(FishingSeasonStandingDto.From)]);
}

public sealed record FishingSeasonBoardDto(string Board, IReadOnlyList<FishingSeasonStandingDto> Standings);

public sealed record FishingSeasonDetailDto(FishingSeasonDto Season, IReadOnlyList<FishingSeasonBoardDto> Boards)
{
    public static FishingSeasonDetailDto From(FishingSeason season) => new(
        FishingSeasonDto.From(season),
        [.. FishingSeasonBoards.All.Select(board => new FishingSeasonBoardDto(board,
            [.. season.Standings.Where(x => x.Board == board).OrderBy(x => x.Rank).Select(FishingSeasonStandingDto.From)]))]);
}

public sealed record MyFishingSeasonDto(
    Guid SeasonId, string Name, int GoldRank, long Gold, int Catches, int Species, double HeaviestWeight, string HeaviestFishName);

public sealed record FishingSeasonsDto(IReadOnlyList<FishingSeasonDto> Seasons, IReadOnlyList<MyFishingSeasonDto> Mine);

public sealed record EndFishingSeasonRequest(string? Name);

public sealed record FishingGoalProgressDto(Guid Id, string Name, FishingGoalPeriod Period, double Current, double Target, int GoldReward, IReadOnlyList<string> PointRewards, bool Completed);

public sealed record MyFishingGoalsDto(bool HasGoals, int Streak, IReadOnlyList<FishingGoalProgressDto> Goals, FishingChannelGoalStatus ChannelGoal);

public sealed record FishingGoalDto(
    Guid Id, string Name, FishingGoalType Type, FishingGoalPeriod Period, double Target, string? MinRarity, string? Category, int? MinStars,
    int GoldReward, IReadOnlyList<FishingGoalPointReward> PointRewards, bool Enabled, int SortOrder);

public sealed record FishingGoalsAdminDto(
    IReadOnlyList<FishingGoalDto> Goals, IReadOnlyList<string> Categories, IReadOnlyList<FishingOptionDto> PointTypes, FishingChannelGoalSettings ChannelGoal,
    FishingChannelGoalStatus ChannelGoalStatus, double NewStreamGapHours);

public sealed record UpdateStreamGapRequest(double Hours);
