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

    // Shipped by the Blazor releases and the separate Setup program; installs from before installed-files.json existed still have them.
    private static readonly string[] LegacyFiles =
    [
        "PenguinTwitchBot.Setup",
        "PenguinTwitchBot.Setup.exe",
        "PenguinTwitchBot.Setup.pdb",
        "PenguinTwitchBot.Setup.staticwebassets.endpoints.json",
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
    /// Cleanup is best-effort: anything that cannot be read is reported through <paramref name="warn"/> and skipped.
    /// </summary>
    public static List<string> FindStaleFiles(string appRoot, IEnumerable<string> incomingEntries, Action<string> warn)
    {
        var incoming = new HashSet<string>(incomingEntries.Select(Normalize), StringComparer.OrdinalIgnoreCase);
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        candidates.UnionWith(ReadManifest(appRoot, warn));
        foreach (var file in LegacyFiles)
        {
            foreach (var suffix in CompressedSuffixes)
            {
                candidates.Add(file + suffix);
            }
        }

        foreach (var directory in LegacyDirectories)
        {
            candidates.UnionWith(ListFiles(appRoot, directory, warn));
        }

        if (incoming.Any(e => e.StartsWith(SpaPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            candidates.UnionWith(ListFiles(appRoot, SpaPrefix, warn));
        }

        return candidates
            .Where(c => !incoming.Contains(c) && IsRemovable(c) && ExistsSafely(appRoot, c))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Deletes what it can, reports the rest through <paramref name="warn"/>, and returns how many files were removed.</summary>
    public static int DeleteFiles(string appRoot, IEnumerable<string> relativePaths, Action<string> warn)
    {
        var removed = 0;
        var root = Path.GetFullPath(appRoot);
        var touchedDirectories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var relativePath in relativePaths)
        {
            try
            {
                var fullPath = Resolve(root, relativePath);
                if (fullPath == null || !IsRemovable(Normalize(relativePath)))
                {
                    continue;
                }

                if (File.Exists(fullPath))
                {
                    ClearReadOnly(fullPath);
                    File.Delete(fullPath);
                    removed++;
                }

                touchedDirectories.Add(Path.GetDirectoryName(fullPath)!);
            }
            catch (Exception ex)
            {
                warn($"Failed to remove stale file '{relativePath}': {ex.Message}");
            }
        }

        foreach (var directory in touchedDirectories.OrderByDescending(d => d.Length))
        {
            try
            {
                RemoveEmptyDirectories(root, directory);
            }
            catch (Exception ex)
            {
                warn($"Failed to remove empty folder '{Path.GetRelativePath(root, directory)}': {ex.Message}");
            }
        }

        return removed;
    }

    public static void WriteManifest(string appRoot, IEnumerable<string> entries)
    {
        var files = entries.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        File.WriteAllText(Path.Combine(appRoot, ManifestFileName), JsonSerializer.Serialize(files));
    }

    private static List<string> ReadManifest(string appRoot, Action<string> warn)
    {
        var path = Path.Combine(appRoot, ManifestFileName);
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path))?.Select(Normalize).ToList() ?? []
                : [];
        }
        catch (Exception ex)
        {
            warn($"Could not read {ManifestFileName}; skipping manifest-based cleanup: {ex.Message}");
            return [];
        }
    }

    private static List<string> ListFiles(string appRoot, string relativeDirectory, Action<string> warn)
    {
        try
        {
            var fullDirectory = Resolve(appRoot, relativeDirectory);
            if (fullDirectory == null || !Directory.Exists(fullDirectory))
            {
                return [];
            }

            return Directory.GetFiles(fullDirectory, "*", SearchOption.AllDirectories)
                .Select(f => Normalize(Path.GetRelativePath(appRoot, f)))
                .ToList();
        }
        catch (Exception ex)
        {
            warn($"Could not list '{relativeDirectory}'; skipping its cleanup: {ex.Message}");
            return [];
        }
    }

    private static bool ExistsSafely(string appRoot, string relativePath)
    {
        try
        {
            return Resolve(appRoot, relativePath) is { } path && File.Exists(path);
        }
        catch (Exception)
        {
            return false;
        }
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
            ClearReadOnly(current);
            Directory.Delete(current);
            current = Path.GetDirectoryName(current)!;
        }
    }

    // Windows refuses to delete read-only files and folders (OneDrive and some copy tools set the attribute).
    private static void ClearReadOnly(string path)
    {
        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReadOnly))
        {
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
    }

    private static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');
}
