namespace PenguinTwitchBot.Models.Api.V1;

public sealed record WheelSliceDto(Guid Id, string Label, float Weight, bool Enabled, string? BackgroundColor, bool Won);

public sealed record WheelDto(
    Guid Id,
    string Name,
    string WinningMessage,
    bool RemoveWinners,
    IReadOnlyList<WheelSliceDto> Properties);

public sealed record WheelSpinSettingsDto(
    double SpinSeconds,
    bool SoundEnabled,
    double Volume,
    bool AutoHide,
    double AutoHideSeconds);

public sealed record WheelsStateDto(
    bool FeatureEnabled,
    string OverlayUrl,
    WheelSpinSettingsDto Settings,
    IReadOnlyList<WheelDto> Wheels);

public sealed record SaveWheelSliceRequest(
    Guid? Id,
    string Label,
    float Weight,
    bool Enabled = true,
    string? BackgroundColor = null);

public sealed record SaveWheelRequest(
    string Name,
    string WinningMessage,
    List<SaveWheelSliceRequest> Properties,
    bool RemoveWinners = false);
