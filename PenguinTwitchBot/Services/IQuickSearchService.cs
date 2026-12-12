namespace PenguinTwitchBot.Services;

public enum QuickSearchResultType
{
    Action,
    Timer,
    Command,
    AudioCommand,
    Keyword,
    ExternalCommand,
    Counter,
    Alias,
    GlobalVariable,
    Viewer,
    Playlist
}

public sealed record QuickSearchResult(
    string Title,
    string Href,
    string Icon,
    string Category,
    QuickSearchResultType ResultType,
    string? Subtitle = null
);

public interface IQuickSearchService
{
    Task<List<QuickSearchResult>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default);
}

