namespace PenguinTwitchBot.Models.Api.V1;

public sealed record KnownBotDto(Guid Id, string Username);

public sealed record AddKnownBotRequest(string? Username);
