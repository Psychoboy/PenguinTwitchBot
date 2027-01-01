namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ScoredGameDto(string Key, string Name, bool HasBest, bool InGameNights);

public sealed record GameLeaderDto(int Rank, string Name, string? Best, int Wins, int Plays);

public sealed record GameLeadersDto(IReadOnlyList<GameLeaderDto> Items);

public sealed record GameNightStandingDto(int Place, string Name, int Points, int Rounds, int RoundWins);

public sealed record GameNightDto(
    Guid Id, string Name, IReadOnlyList<string> Games, IReadOnlyList<int> PlacePoints, DateTime StartedAtUtc, DateTime? EndedAtUtc,
    int Rounds, IReadOnlyList<GameNightStandingDto> Standings);

public sealed record GameNightStateDto(GameNightDto? Current, IReadOnlyList<GameNightDto> History, IReadOnlyList<int> DefaultPlacePoints);

public sealed record StartGameNightRequest(string? Name, IReadOnlyList<string>? Games, IReadOnlyList<int>? PlacePoints);

public sealed record PrizeWinnerDto(Guid Id, string SourceName, string Label, string Value, bool IsViewer, DateTime WonAtUtc);

public sealed record PrizeWinnersDto(IReadOnlyList<PrizeWinnerDto> Items, int Total);
