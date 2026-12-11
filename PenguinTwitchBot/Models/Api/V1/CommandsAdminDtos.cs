namespace PenguinTwitchBot.Models.Api.V1;

public sealed record CommandPointTypeDto(Guid Id, string Name);

public sealed record DefaultCommandAdminDto(
    Guid Id,
    string CommandName,
    string CustomCommandName,
    string ModuleName,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool DisabledByFeature,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record UpdateDefaultCommandRequest(
    string CustomCommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record AliasAdminDto(Guid Id, string AliasName, string CommandName);

public sealed record SaveAliasRequest(string AliasName, string CommandName);

public sealed record ExternalCommandAdminDto(
    Guid Id,
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record SaveExternalCommandRequest(
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi,
    Guid? PointTypeId = null,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record LinkedCommandActionDto(
    Guid Id,
    string Name,
    string? Group,
    bool Enabled,
    int SubActionCount);

public sealed record ActionCommandAdminDto(
    Guid Id,
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record SaveActionCommandRequest(
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record KeywordAdminDto(
    Guid Id,
    string CommandName,
    string Response,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool IsRegex,
    bool IsCaseSensitive,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record SaveKeywordRequest(
    string CommandName,
    string Response,
    string Category,
    string Description,
    string MinimumRank,
    int UserCooldown,
    int GlobalCooldown,
    bool IsRegex,
    bool IsCaseSensitive,
    bool Disabled,
    int Cost = 0,
    Guid? PointTypeId = null,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool ExcludeFromUi = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record AudioCommandAdminDto(
    Guid Id,
    string CommandName,
    string AudioFile,
    string? PreviewUrl,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record AudioCommandsAdminStateDto(
    IReadOnlyList<AudioCommandAdminDto> Commands,
    IReadOnlyList<string> AvailableAudioFiles,
    IReadOnlyList<CommandPointTypeDto> PointTypes,
    IReadOnlyDictionary<string, string>? AudioFilePreviewUrls = null);

public sealed record AudioUploadResultDto(
    string BaseName,
    string FileName,
    string? PreviewUrl);

public sealed record SaveAudioCommandRequest(
    string CommandName,
    string AudioFile,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool ExcludeFromUi = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record ActiveCooldownDto(
    Guid Id,
    string CommandName,
    string UserName,
    bool IsGlobal,
    DateTime ExpiresAtUtc);
