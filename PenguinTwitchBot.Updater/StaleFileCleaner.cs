using System.Text.Json;

namespace PenguinTwitchBot.Updater;

internal static class StaleFileCleaner
{
    public const string ManifestFileName = "installed-files.json";

    private const string SpaPrefix = "wwwroot/app/";

    private static readonly string[] ProtectedPrefixes =
    [
        "wwwroot/alerts/",
        "wwwroot/audio/",
        "wwwroot/gifs/",
        "wwwroot/media/",
        "wwwroot/tts/",
        "Updater/",
    ];

    // Shipped by the last Blazor release; installs from before installed-files.json existed still have them.
    private static readonly string[] LegacyFiles =
    [
        "wwwroot/PenguinTwitchBot.styles.css",
        "wwwroot/_framework/blazor.server.js",
        "wwwroot/_framework/blazor.server.js.map",
        "wwwroot/_framework/blazor.web.js",
        "wwwroot/_framework/blazor.web.js.map",
        "wwwroot/css/app.css",
        "wwwroot/css/site.css",
        "wwwroot/img/wheelBackground.svg",
        "wwwroot/js/blazor-reconnect.js",
        "wwwroot/js/fishingSignalR.js",
        "wwwroot/js/homepageMasonry.js",
        "wwwroot/js/overlay-editor.js",
        "wwwroot/js/reconnecting-websocket/lH5l.png",
        "wwwroot/js/site-title.js",
        "wwwroot/js/site.js",
        "wwwroot/js/starshipEditor.js",
        "wwwroot/js/viewer-audio-preview.js",
    ];

    private static readonly string[] LegacyDirectories =
    [
        "wwwroot/_content/BlazorTime/",
        "wwwroot/_content/MudBlazor/",
        "wwwroot/css/bootstrap/",
        "wwwroot/css/open-iconic/",
        "wwwroot/js/interact/",
        "wwwroot/lib/",
    ];

    private static readonly string[] CompressedSuffixes = ["", ".br", ".gz"];

    /// <summary>
    /// Files that a previous install shipped but the incoming package no longer contains: anything in the last
    /// recorded install manifest, the known Blazor-era files, and any SPA file when the package carries the SPA.
    /// </summary>
    public static List<string> FindStaleFiles(string appRoot, IEnumerable<string> incomingEntries)
    {
        var incoming = new HashSet<string>(incomingEntries.Select(Normalize), StringComparer.OrdinalIgnoreCase);
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        candidates.UnionWith(ReadManifest(appRoot));
        foreach (var file in LegacyFiles)
        {
            foreach (var suffix in CompressedSuffixes)
            {
                candidates.Add(file + suffix);
            }
        }

        foreach (var directory in LegacyDirectories)
        {
            candidates.UnionWith(ListFiles(appRoot, directory));
        }

        if (incoming.Any(e => e.StartsWith(SpaPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            candidates.UnionWith(ListFiles(appRoot, SpaPrefix));
        }

        return candidates
            .Where(c => !incoming.Contains(c) && IsRemovable(c) && Resolve(appRoot, c) is { } path && File.Exists(path))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void DeleteFiles(string appRoot, IEnumerable<string> relativePaths, Action<string> warn)
    {
        var root = Path.GetFullPath(appRoot);
        var touchedDirectories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var relativePath in relativePaths)
        {
            var fullPath = Resolve(root, relativePath);
            if (fullPath == null || !IsRemovable(Normalize(relativePath)))
            {
                continue;
            }

            try
            {
                File.Delete(fullPath);
                touchedDirectories.Add(Path.GetDirectoryName(fullPath)!);
            }
            catch (Exception ex)
            {
                warn($"Failed to remove stale file '{relativePath}': {ex.Message}");
            }
        }

        foreach (var directory in touchedDirectories.OrderByDescending(d => d.Length))
        {
            RemoveEmptyDirectories(root, directory);
        }
    }

    public static void WriteManifest(string appRoot, IEnumerable<string> entries)
    {
        var files = entries.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        File.WriteAllText(Path.Combine(appRoot, ManifestFileName), JsonSerializer.Serialize(files));
    }

    private static List<string> ReadManifest(string appRoot)
    {
        var path = Path.Combine(appRoot, ManifestFileName);
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path))?.Select(Normalize).ToList() ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static IEnumerable<string> ListFiles(string appRoot, string relativeDirectory)
    {
        var fullDirectory = Resolve(appRoot, relativeDirectory);
        if (fullDirectory == null || !Directory.Exists(fullDirectory))
        {
            return [];
        }

        return Directory.GetFiles(fullDirectory, "*", SearchOption.AllDirectories)
            .Select(f => Normalize(Path.GetRelativePath(appRoot, f)));
    }

    private static bool IsRemovable(string relativePath)
    {
        var fileName = Path.GetFileName(relativePath);
        if (fileName.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase)
            || string.Equals(relativePath, ManifestFileName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !ProtectedPrefixes.Any(p => relativePath.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    private static string? Resolve(string appRoot, string relativePath)
    {
        var normalized = Normalize(relativePath);
        if (normalized.Length == 0 || Path.IsPathRooted(normalized) || normalized.Split('/').Any(s => s == ".."))
        {
            return null;
        }

        var root = Path.GetFullPath(appRoot);
        var fullPath = Path.GetFullPath(Path.Combine(root, normalized));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal) ? fullPath : null;
    }

    private static void RemoveEmptyDirectories(string root, string directory)
    {
        var current = directory;
        while (!string.Equals(Path.TrimEndingDirectorySeparator(current), Path.TrimEndingDirectorySeparator(root), StringComparison.Ordinal)
            && current.StartsWith(root, StringComparison.Ordinal)
            && Directory.Exists(current)
            && !Directory.EnumerateFileSystemEntries(current).Any())
        {
            Directory.Delete(current);
            current = Path.GetDirectoryName(current)!;
        }
    }

    private static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');
}
