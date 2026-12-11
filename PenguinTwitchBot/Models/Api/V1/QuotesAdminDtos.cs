namespace PenguinTwitchBot.Models.Api.V1;

public sealed record QuoteManagementStateDto(bool FeatureEnabled, IReadOnlyList<QuoteDto> Items);

public sealed record CreateQuoteRequest(string? Quote, string? Game, string? CreatedBy);

public sealed record UpdateQuoteRequest(string? Quote, string? Game);
