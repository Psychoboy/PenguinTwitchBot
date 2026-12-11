using PenguinTwitchBot.Updater;
using Xunit;

namespace PenguinTwitchBot.Test.Updater;

public sealed class StaleFileCleanerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ptb-cleaner-{Guid.NewGuid():N}");

    public StaleFileCleanerTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private void Touch(params string[] relativePaths)
    {
        foreach (var relativePath in relativePaths)
        {
            var full = Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, "x");
        }
    }

    private bool Exists(string relativePath) => File.Exists(Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    [Fact]
    public void RemovesBlazorLeftoversButKeepsCurrentAndUserFiles()
    {
        Touch(
            "wwwroot/js/site.js", "wwwroot/js/site.js.br", "wwwroot/js/site.js.gz",
            "wwwroot/_framework/blazor.server.js",
            "wwwroot/_content/MudBlazor/MudBlazor.min.css",
            "wwwroot/lib/jquery/dist/jquery.js",
            "wwwroot/css/site.css", "wwwroot/css/credits-overlay.css",
            "wwwroot/media/user-upload.png", "wwwroot/alerts/custom.mp3", "appsettings.json", "custom.txt");
        var incoming = new[] { "PenguinTwitchBot", "wwwroot/css/credits-overlay.css" };

        var stale = StaleFileCleaner.FindStaleFiles(_root, incoming);
        StaleFileCleaner.DeleteFiles(_root, stale, _ => { });

        Assert.False(Exists("wwwroot/js/site.js"));
        Assert.False(Exists("wwwroot/js/site.js.br"));
        Assert.False(Exists("wwwroot/js/site.js.gz"));
        Assert.False(Exists("wwwroot/_framework/blazor.server.js"));
        Assert.False(Exists("wwwroot/_content/MudBlazor/MudBlazor.min.css"));
        Assert.False(Exists("wwwroot/css/site.css"));
        Assert.False(Directory.Exists(Path.Combine(_root, "wwwroot", "lib")));
        Assert.False(Directory.Exists(Path.Combine(_root, "wwwroot", "_content")));
        Assert.True(Exists("wwwroot/css/credits-overlay.css"));
        Assert.True(Exists("wwwroot/media/user-upload.png"));
        Assert.True(Exists("wwwroot/alerts/custom.mp3"));
        Assert.True(Exists("appsettings.json"));
        Assert.True(Exists("custom.txt"));
    }

    [Fact]
    public void RemovesFilesFromThePreviousManifestThatTheNewPackageDropped()
    {
        Touch("PenguinTwitchBot", "old-native.so", "wwwroot/help/old.png", "user-notes.txt");
        StaleFileCleaner.WriteManifest(_root, ["PenguinTwitchBot", "old-native.so", "wwwroot\\help\\old.png"]);

        var stale = StaleFileCleaner.FindStaleFiles(_root, ["PenguinTwitchBot", "wwwroot/help/new.png"]);

        Assert.Equal(["old-native.so", "wwwroot/help/old.png"], stale);
    }

    [Fact]
    public void PrunesOldSpaFilesOnlyWhenThePackageShipsTheSpa()
    {
        Touch("wwwroot/app/index.html", "wwwroot/app/assets/index-old.js", "wwwroot/app/assets/index-new.js");

        Assert.Empty(StaleFileCleaner.FindStaleFiles(_root, ["PenguinTwitchBot"]));
        Assert.Equal(
            ["wwwroot/app/assets/index-old.js"],
            StaleFileCleaner.FindStaleFiles(_root, ["wwwroot/app/index.html", "wwwroot/app/assets/index-new.js"]));
    }

    [Fact]
    public void IgnoresUnsafeAndProtectedManifestEntries()
    {
        var outside = Path.Combine(Path.GetTempPath(), $"ptb-outside-{Guid.NewGuid():N}.txt");
        File.WriteAllText(outside, "keep");
        try
        {
            Touch("appsettings.Production.json", "wwwroot/gifs/a.gif", "Updater/PenguinTwitchBot.Updater");
            StaleFileCleaner.WriteManifest(_root, ["../" + Path.GetFileName(outside), outside, "appsettings.Production.json", "wwwroot/gifs/a.gif", "Updater/PenguinTwitchBot.Updater"]);

            var stale = StaleFileCleaner.FindStaleFiles(_root, []);
            StaleFileCleaner.DeleteFiles(_root, ["../" + Path.GetFileName(outside), outside], _ => { });

            Assert.Empty(stale);
            Assert.True(File.Exists(outside));
        }
        finally
        {
            File.Delete(outside);
        }
    }

    [Fact]
    public void KeepsDirectoriesThatStillContainFiles()
    {
        Touch("wwwroot/js/reconnecting-websocket/lH5l.png", "wwwroot/js/reconnecting-websocket/reconnectingWS.min.js");

        StaleFileCleaner.DeleteFiles(_root, StaleFileCleaner.FindStaleFiles(_root, ["wwwroot/js/reconnecting-websocket/reconnectingWS.min.js"]), _ => { });

        Assert.False(Exists("wwwroot/js/reconnecting-websocket/lH5l.png"));
        Assert.True(Exists("wwwroot/js/reconnecting-websocket/reconnectingWS.min.js"));
    }
}
