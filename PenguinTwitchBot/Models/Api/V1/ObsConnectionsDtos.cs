namespace PenguinTwitchBot.Models.Api.V1;

public sealed record ObsConnectionDto(
    Guid Id,
    string Name,
    string Url,
    bool HasPassword,
    bool Enabled,
    bool IsConnected,
    DateTime? LastConnectedUtc,
    string? LastError);

/// <summary>A null password on update keeps the stored one; an empty string clears it.</summary>
public sealed record SaveObsConnectionRequest(string? Name, string? Url, string? Password, bool Enabled);

public sealed record ObsConnectionEnabledRequest(bool Enabled);

public sealed record ObsConnectionTestResultDto(bool Success);
