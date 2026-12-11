namespace PenguinTwitchBot.Models.Api.V1;

public sealed record WheelSliceDto(Guid Id, string Label, float Weight);

public sealed record WheelDto(
    Guid Id,
    string Name,
    string WinningMessage,
    IReadOnlyList<WheelSliceDto> Properties);

public sealed record WheelsStateDto(
    bool FeatureEnabled,
    string OverlayUrl,
    IReadOnlyList<WheelDto> Wheels);

public sealed record SaveWheelSliceRequest(Guid? Id, string Label, float Weight);

public sealed record SaveWheelRequest(
    string Name,
    string WinningMessage,
    List<SaveWheelSliceRequest> Properties);
