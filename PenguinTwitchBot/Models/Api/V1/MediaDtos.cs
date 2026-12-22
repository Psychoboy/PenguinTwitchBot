namespace PenguinTwitchBot.Models.Api.V1;

public sealed record MediaFileDto(
    string FileName,
    string BaseName,
    string RelativeUrl,
    long SizeBytes,
    DateTime LastModifiedUtc,
    string Extension,
    bool IsImage,
    bool IsVideo,
    bool IsAudio);

public sealed record MediaUploadResponseDto(
    string BaseName,
    string FileName,
    string RelativeUrl);

public sealed record MediaSettingsDto(int MaxUploadSizeMb, int MaxAllowedUploadSizeMb);

public sealed record SaveMediaSettingsRequest(int MaxUploadSizeMb);
