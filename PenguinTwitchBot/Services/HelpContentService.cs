using System.Collections.Concurrent;
using System.Text.Json;

namespace PenguinTwitchBot.Services;

public record HelpTabItem(string Title, string Icon, string Markdown, string File = "", string? Docs = null);

public record HelpTopic(string Id, string Title, string Icon, List<HelpTabItem> Tabs, string? Markdown = null);

public interface IHelpContentService
{
    Task<HelpTopic?> GetTopicAsync(string topicId);
    Task<string> GetMarkdownFileAsync(string relativePath);
}

public class HelpContentService(IWebHostEnvironment environment) : IHelpContentService
{
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);

    private readonly Lazy<Dictionary<string, TopicDefinition>> _topics = new(() => LoadTopics(HelpRoot(environment)));

    private sealed record TopicDefinition(string Id, string Title, string Icon, List<TabDefinition> Tabs);

    private sealed record TabDefinition(string Title, string Icon, string File, string? Docs = null);

    public IReadOnlyCollection<string> TopicIds => _topics.Value.Keys;

    public async Task<HelpTopic?> GetTopicAsync(string topicId)
    {
        if (!_topics.Value.TryGetValue(topicId, out var def))
        {
            return null;
        }

        var tabs = new List<HelpTabItem>();
        foreach (var tab in def.Tabs)
        {
            var content = await GetMarkdownFileAsync(tab.File);
            tabs.Add(new HelpTabItem(tab.Title, tab.Icon, content, tab.File, tab.Docs));
        }

        return new HelpTopic(topicId, def.Title, def.Icon, tabs);
    }

    public async Task<string> GetMarkdownFileAsync(string relativePath)
    {
        var cleanPath = relativePath.TrimStart('/', '\\').Replace('\\', '/');
        if (_cache.TryGetValue(cleanPath, out var cached))
        {
            return cached;
        }

        try
        {
            var fullPath = Path.Combine(HelpRoot(environment), cleanPath);
            if (File.Exists(fullPath))
            {
                var text = await File.ReadAllTextAsync(fullPath);
                _cache[cleanPath] = text;
                return text;
            }
        }
        catch
        {
            // Fallback gracefully on read errors
        }

        return $"*Documentation file `{cleanPath}` is being prepared.*";
    }

    private static string HelpRoot(IWebHostEnvironment environment) =>
        Path.Combine(environment.WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"), "help");

    private static Dictionary<string, TopicDefinition> LoadTopics(string helpRoot)
    {
        var json = File.ReadAllText(Path.Combine(helpRoot, "topics.json"));
        var topics = JsonSerializer.Deserialize<List<TopicDefinition>>(json, JsonSerializerOptions.Web) ?? [];
        return topics.ToDictionary(topic => topic.Id, StringComparer.OrdinalIgnoreCase);
    }
}
