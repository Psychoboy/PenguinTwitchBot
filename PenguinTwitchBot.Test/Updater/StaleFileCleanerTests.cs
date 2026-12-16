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

    [Theory]
    [InlineData("PenguinTwitchBot.Setup")]
    [InlineData("PenguinTwitchBot.Setup.exe")]
    public void RemovesTheOldSetupProgram(string fileName)
    {
        Touch(fileName, "PenguinTwitchBot", "appsettings.secrets.json");

        var stale = StaleFileCleaner.FindStaleFiles(_root, ["PenguinTwitchBot"], _ => { });

        Assert.Equal([fileName], stale);
    }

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

        var stale = StaleFileCleaner.FindStaleFiles(_root, incoming, _ => { });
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

        var stale = StaleFileCleaner.FindStaleFiles(_root, ["PenguinTwitchBot", "wwwroot/help/new.png"], _ => { });

        Assert.Equal(["old-native.so", "wwwroot/help/old.png"], stale);
    }

    [Fact]
    public void PrunesOldSpaFilesOnlyWhenThePackageShipsTheSpa()
    {
        Touch("wwwroot/app/index.html", "wwwroot/app/assets/index-old.js", "wwwroot/app/assets/index-new.js");

        Assert.Empty(StaleFileCleaner.FindStaleFiles(_root, ["PenguinTwitchBot"], _ => { }));
        Assert.Equal(
            ["wwwroot/app/assets/index-old.js"],
            StaleFileCleaner.FindStaleFiles(_root, ["wwwroot/app/index.html", "wwwroot/app/assets/index-new.js"], _ => { }));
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

            var stale = StaleFileCleaner.FindStaleFiles(_root, [], _ => { });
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

        StaleFileCleaner.DeleteFiles(_root, StaleFileCleaner.FindStaleFiles(_root, ["wwwroot/js/reconnecting-websocket/reconnectingWS.min.js"], _ => { }), _ => { });

        Assert.False(Exists("wwwroot/js/reconnecting-websocket/lH5l.png"));
        Assert.True(Exists("wwwroot/js/reconnecting-websocket/reconnectingWS.min.js"));
    }

    [Fact]
    public void UnreadableFoldersAreSkippedWithAWarning()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Touch("wwwroot/lib/jquery/dist/jquery.js", "wwwroot/js/site.js");
        var locked = Path.Combine(_root, "wwwroot", "lib", "jquery");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            var warnings = new List<string>();

            var stale = StaleFileCleaner.FindStaleFiles(_root, [], warnings.Add);

            Assert.Equal(["wwwroot/js/site.js"], stale);
            Assert.Contains(warnings, w => w.Contains("wwwroot/lib/"));
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void FilesThatCannotBeDeletedAreReportedAndTheRestAreRemoved()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Touch("wwwroot/js/site.js", "wwwroot/lib/jquery/dist/jquery.js");
        var readOnlyFolder = Path.Combine(_root, "wwwroot", "lib", "jquery", "dist");
        File.SetUnixFileMode(readOnlyFolder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var warnings = new List<string>();

            StaleFileCleaner.DeleteFiles(_root, ["wwwroot/lib/jquery/dist/jquery.js", "wwwroot/js/site.js"], warnings.Add);

            Assert.False(Exists("wwwroot/js/site.js"));
            Assert.True(Exists("wwwroot/lib/jquery/dist/jquery.js"));
            Assert.Contains(warnings, w => w.Contains("jquery.js"));
        }
        finally
        {
            File.SetUnixFileMode(readOnlyFolder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void UnreadableManifestFallsBackWithAWarning()
    {
        File.WriteAllText(Path.Combine(_root, StaleFileCleaner.ManifestFileName), "{not json");
        Touch("wwwroot/js/site.js");
        var warnings = new List<string>();

        var stale = StaleFileCleaner.FindStaleFiles(_root, [], warnings.Add);

        Assert.Equal(["wwwroot/js/site.js"], stale);
        Assert.Contains(warnings, w => w.Contains(StaleFileCleaner.ManifestFileName));
    }

    [Fact]
    public void RemovesReadOnlyFilesAndFolders()
    {
        Touch("wwwroot/_content/BlazorTime/blazorTime.js");
        var file = Path.Combine(_root, "wwwroot", "_content", "BlazorTime", "blazorTime.js");
        var folder = Path.GetDirectoryName(file)!;
        File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.ReadOnly);
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly);
        }

        var warnings = new List<string>();
        StaleFileCleaner.DeleteFiles(_root, StaleFileCleaner.FindStaleFiles(_root, [], warnings.Add), warnings.Add);

        Assert.Empty(warnings);
        Assert.False(File.Exists(file));
        Assert.False(Directory.Exists(Path.Combine(_root, "wwwroot", "_content")));
    }
}
