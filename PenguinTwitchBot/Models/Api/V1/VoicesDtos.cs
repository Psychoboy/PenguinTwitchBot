namespace PenguinTwitchBot.Models.Api.V1;

public sealed record VoiceDto(string Type, string Name, string? LanguageCode, string Sex);

public sealed record RegisteredVoiceDto(Guid Id, string Type, string Name, string? LanguageCode, string Sex);

public sealed record UserVoiceDto(Guid Id, string Username, bool IsMatched, string Type, string Name, string? LanguageCode, string Sex);

public sealed record PiperVoiceDto(string Type, string Name, string? LanguageCode, string Sex, bool IsCompatible, bool IsDownloaded);

public sealed record PiperCachedModelDto(string Key, long SizeBytes);

public sealed record GoogleEngineStatusDto(bool Configured, int VoiceCount, DateTime? RefreshedUtc);

public sealed record VoicesStateDto(
    bool TtsEnabled,
    int KokoroThreads,
    int MaxKokoroThreads,
    IReadOnlyList<RegisteredVoiceDto> RegisteredVoices,
    IReadOnlyList<UserVoiceDto> UserVoices,
    GoogleEngineStatusDto Google,
    IReadOnlyList<PiperCachedModelDto> PiperCachedModels,
    IReadOnlyList<TtsPronunciationDto> Pronunciations);

public sealed record GoogleVoiceCatalogDto(bool Configured, DateTime? RefreshedUtc, IReadOnlyList<VoiceDto> Voices);

public sealed record AssignUserVoiceRequest(string Username, VoiceDto Voice);

public sealed record UpdateKokoroThreadsRequest(int Threads);

public sealed record TtsPronunciationDto(string Word, string SpokenAs);

public sealed record UpdatePronunciationsRequest(IReadOnlyList<TtsPronunciationDto> Pronunciations);

public sealed record PreviewVoiceRequest(string Type, string Name, string? LanguageCode, string Sex, string? Text);

public sealed record VoicePreviewResponse(string Url);
