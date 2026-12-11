using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.DatabaseTools;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public sealed class MaintenanceAdminControllersTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"ptb-maint-{Guid.NewGuid():N}");
    private readonly IBackupTools _backupTools = Substitute.For<IBackupTools>();
    private readonly IDatabaseBackupAdmin _backupAdmin = Substitute.For<IDatabaseBackupAdmin>();
    private readonly IBackupSettingsService _backupSettings = Substitute.For<IBackupSettingsService>();

    public MaintenanceAdminControllersTests()
    {
        Directory.CreateDirectory(_dir);
        _backupTools.BackupDirectory.Returns(_dir);
        _backupTools.GetBackupFiles(_dir).Returns([]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static int StatusOf(IActionResult result) => Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode ?? 0;

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<ObjectResult>(result.Result).Value);

    private BackupsController Backups() =>
        new(_backupTools, _backupAdmin, _backupSettings, NullLogger<BackupsController>.Instance);

    private string WriteFile(string name, string content = "zip")
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static BackupManifest Manifest(params int[] rowCounts)
    {
        var manifest = new BackupManifest { LatestMigrationId = "20260101000000_Init" };
        for (var i = 0; i < rowCounts.Length; i++)
        {
            manifest.Tables[$"t{i}"] = new BackupTableManifestEntry { RowCount = rowCounts[i] };
        }
        return manifest;
    }

    private static FormFile Upload(string fileName, byte[] content) =>
        new(new MemoryStream(content), 0, content.Length, "file", fileName);

    #region Backups

    [Theory]
    [InlineData("backup.zip", "backup.zip")]
    [InlineData("../../evil.zip", "evil.zip")]
    [InlineData("C:\\temp\\nested\\upload.ZIP", "upload.zip")]
    [InlineData(".zip", "uploaded_backup.zip")]
    [InlineData("notes.txt", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Backups_SanitizeUploadNameStripsPathsAndRequiresZip(string? raw, string? expected)
    {
        Assert.Equal(expected, BackupsController.SanitizeUploadName(raw));
    }

    [Fact]
    public void Backups_UniqueDestinationNeverReusesExistingFiles()
    {
        Assert.Equal(Path.Combine(_dir, "fresh.zip"), BackupsController.UniqueDestination(_dir, "fresh.zip"));

        WriteFile("taken.zip");
        var second = BackupsController.UniqueDestination(_dir, "taken.zip");
        Assert.StartsWith(Path.Combine(_dir, "taken_"), second);
        Assert.EndsWith(".zip", second);
        Assert.False(File.Exists(second));

        File.WriteAllText(second, "zip");
        var third = BackupsController.UniqueDestination(_dir, "taken.zip");
        Assert.NotEqual(second, third);
        Assert.False(File.Exists(third));
    }

    [Theory]
    [InlineData("../outside.zip")]
    [InlineData("..\\outside.zip")]
    [InlineData("sub/inner.zip")]
    [InlineData("present.txt")]
    [InlineData("missing.zip")]
    [InlineData("")]
    public void Backups_ResolveBackupPathRejectsAnythingOutsideTheDirectory(string name)
    {
        WriteFile("present.txt");
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        WriteFile(Path.Combine("sub", "inner.zip"));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(_dir)!, "outside.zip"), "x");

        try
        {
            Assert.Null(BackupsController.ResolveBackupPath(_dir, name));
        }
        finally
        {
            File.Delete(Path.Combine(Path.GetDirectoryName(_dir)!, "outside.zip"));
        }
    }

    [Fact]
    public void Backups_DownloadServesOnlyFilesInsideTheBackupDirectory()
    {
        var path = WriteFile("backup_1.zip");
        var controller = Backups();

        var file = Assert.IsType<PhysicalFileResult>(controller.DownloadBackup("backup_1.zip"));
        Assert.Equal(Path.GetFullPath(path), file.FileName);
        Assert.Equal("backup_1.zip", file.FileDownloadName);
        Assert.IsType<NotFoundResult>(controller.DownloadBackup("../backup_1.zip"));
    }

    [Fact]
    public async Task Backups_ListOrdersNewestFirstAndFlagsLegacyArchives()
    {
        var older = new FileInfo(WriteFile("older.zip"));
        older.CreationTimeUtc = DateTime.UtcNow.AddDays(-2);
        var newer = new FileInfo(WriteFile("newer.zip"));
        newer.CreationTimeUtc = DateTime.UtcNow.AddDays(-1);
        _backupTools.GetBackupFiles(_dir).Returns([older, newer]);
        _backupTools.ReadBackupManifest(newer.FullName).Returns(Manifest(2, 3));
        _backupTools.ReadBackupManifest(older.FullName).Throws(new InvalidOperationException("no manifest"));

        var list = ValueOf(await Backups().GetBackups());

        Assert.Equal(["newer.zip", "older.zip"], list.Backups.Select(b => b.Name));
        var current = list.Backups[0];
        Assert.True(current.CanRestore);
        Assert.Equal((BackupManifest.CurrentFormatVersion, 2, 5L), (current.FormatVersion, current.TableCount, current.TotalRows));
        var legacy = list.Backups[1];
        Assert.False(legacy.CanRestore);
        Assert.Null(legacy.FormatVersion);
        Assert.Null(legacy.TotalRows);
        Assert.False(list.IsBusy);
    }

    [Fact]
    public async Task Backups_CreateReportsFailure()
    {
        _backupAdmin.BackupDatabase().Returns(false, true);
        var controller = Backups();

        Assert.Equal(StatusCodes.Status500InternalServerError, StatusOf(await controller.CreateBackup()));
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.CreateBackup()));
    }

    [Fact]
    public async Task Backups_CreateWhileRestoreRunsReturnsConflict()
    {
        var path = WriteFile("restore.zip");
        _backupTools.ReadBackupManifest(path).Returns(Manifest(1));
        var gate = new TaskCompletionSource();
        _backupAdmin.RestoreDatabase(path).Returns(gate.Task);
        var controller = Backups();

        var restore = controller.RestoreBackup("restore.zip");
        try
        {
            Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.CreateBackup()));
            Assert.True(ValueOf(await controller.GetBackups()).IsBusy);
        }
        finally
        {
            gate.SetResult();
        }
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await restore));
        await _backupAdmin.DidNotReceive().BackupDatabase();
    }

    [Fact]
    public async Task Backups_RestoreRejectsMissingAndLegacyArchives()
    {
        var legacy = WriteFile("legacy.zip");
        _backupTools.ReadBackupManifest(legacy).Throws(new InvalidOperationException("no manifest"));
        var controller = Backups();

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.RestoreBackup("missing.zip")));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.RestoreBackup("../legacy.zip")));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.RestoreBackup("legacy.zip")));
        await _backupAdmin.DidNotReceiveWithAnyArgs().RestoreDatabase(default!);
    }

    [Fact]
    public async Task Backups_RestoreFailureReturnsProblemAndReleasesTheLock()
    {
        var path = WriteFile("restore.zip");
        _backupTools.ReadBackupManifest(path).Returns(Manifest(1));
        _backupAdmin.RestoreDatabase(path).ThrowsAsync(new InvalidOperationException("Migration mismatch"));
        _backupAdmin.BackupDatabase().Returns(true);
        var controller = Backups();

        var problem = Assert.IsType<ObjectResult>(await controller.RestoreBackup("restore.zip"));
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
        Assert.Equal("Migration mismatch", Assert.IsType<ProblemDetails>(problem.Value).Detail);
        Assert.Equal(StatusCodes.Status204NoContent, StatusOf(await controller.CreateBackup()));
    }

    [Fact]
    public async Task Backups_UploadRejectsInvalidArchivesWithoutStoringThem()
    {
        _backupTools.ValidateBackupArchive(Arg.Any<string>()).Throws(new InvalidOperationException("Backup archive does not contain a manifest.json file."));
        var controller = Backups();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.UploadBackup(null)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.UploadBackup(Upload("notes.txt", [1]))));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.UploadBackup(Upload("bad.zip", [1, 2, 3]))));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Backups_UploadStoresSanitizedNameAndAvoidsOverwriting()
    {
        WriteFile("evil.zip", "original");
        _backupTools.ValidateBackupArchive(Arg.Any<string>()).Returns(Manifest(4));
        _backupTools.ReadBackupManifest(Arg.Any<string>()).Returns(Manifest(4));

        var uploaded = ValueOf(await Backups().UploadBackup(Upload("../../evil.zip", [9, 9])));

        Assert.StartsWith("evil_", uploaded.Name);
        Assert.EndsWith(".zip", uploaded.Name);
        Assert.Equal("original", File.ReadAllText(Path.Combine(_dir, "evil.zip")));
        Assert.Equal([9, 9], File.ReadAllBytes(Path.Combine(_dir, uploaded.Name)));
        Assert.Equal(4L, uploaded.TotalRows);
    }

    [Theory]
    [InlineData(null, 15, 12)]
    [InlineData(0, 15, 12)]
    [InlineData(1001, 15, 12)]
    [InlineData(15, 0, 12)]
    [InlineData(15, 3651, 12)]
    [InlineData(15, 15, -1)]
    [InlineData(15, 15, 121)]
    public async Task Backups_SaveRetentionValidatesRanges(int? count, int? days, int? months)
    {
        var result = await Backups().SaveRetention(new SaveBackupRetentionRequest(count, days, months));

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
        await _backupSettings.DidNotReceiveWithAnyArgs().SetBackupCountToKeepAsync(default);
    }

    [Fact]
    public async Task Backups_SaveRetentionPersistsAllValues()
    {
        _backupSettings.GetBackupCountToKeepAsync(BackupsController.DefaultCountToKeep).Returns(20);
        _backupSettings.GetBackupDaysToKeepAsync(BackupsController.DefaultDaysToKeep).Returns(30);
        _backupSettings.GetBackupChatHistoryMonthsToKeepAsync(BackupsController.DefaultChatHistoryMonths).Returns(0);

        var saved = ValueOf(await Backups().SaveRetention(new SaveBackupRetentionRequest(20, 30, 0)));

        await _backupSettings.Received(1).SetBackupCountToKeepAsync(20);
        await _backupSettings.Received(1).SetBackupDaysToKeepAsync(30);
        await _backupSettings.Received(1).SetBackupChatHistoryMonthsToKeepAsync(0);
        Assert.Equal(new BackupRetentionDto(20, 30, 0), saved);
    }

    #endregion

    #region Updates

    private readonly IVersionCheckService _versions = Substitute.For<IVersionCheckService>();
    private readonly IUpdateChannelSettingsService _channel = Substitute.For<IUpdateChannelSettingsService>();
    private readonly IManualUpdateRunner _runner = Substitute.For<IManualUpdateRunner>();

    private UpdatesController Updates() => new(_versions, _channel, _runner, NullLogger<UpdatesController>.Instance);

    [Fact]
    public async Task Updates_StatusFlagsCurrentAndLatestAndRendersNotesSafely()
    {
        _versions.CurrentVersion.Returns("1.0.0");
        _versions.LatestVersion.Returns("1.1.0");
        _versions.AvailableReleases.Returns([
            new ReleaseInfo { TagName = "v1.1.0", Version = "1.1.0", Title = "New", Body = "**Bold** <script>alert(1)</script>" },
            new ReleaseInfo { TagName = "v1.0.0", Version = "1.0.0", Title = "Old" },
        ]);
        _channel.GetIncludePreviewReleasesAsync(false).Returns(true);

        var status = ValueOf(await Updates().GetStatus());

        Assert.True(status.IncludePreviewReleases);
        Assert.Equal((true, false), (status.Releases[0].IsLatest, status.Releases[0].IsCurrent));
        Assert.Equal((false, true), (status.Releases[1].IsLatest, status.Releases[1].IsCurrent));
        Assert.Contains("<strong>Bold</strong>", status.Releases[0].BodyHtml);
        Assert.DoesNotContain("<script", status.Releases[0].BodyHtml);
    }

    [Fact]
    public async Task Updates_StatusFallsBackToServiceChannelWhenSettingReadFails()
    {
        _versions.CurrentVersion.Returns("1.0.0");
        _versions.AvailableReleases.Returns([]);
        _versions.IncludePreviewReleases.Returns(true);
        _channel.GetIncludePreviewReleasesAsync(Arg.Any<bool>()).ThrowsAsync(new InvalidOperationException("db down"));

        Assert.True(ValueOf(await Updates().GetStatus()).IncludePreviewReleases);
    }

    [Fact]
    public async Task Updates_CheckFailureReturnsBadGateway()
    {
        _versions.RefreshNowAsync(Arg.Any<CancellationToken>()).Returns(false);

        Assert.Equal(StatusCodes.Status502BadGateway, StatusOf(await Updates().CheckForUpdates()));
    }

    [Fact]
    public async Task Updates_SaveChannelRequiresValue()
    {
        _versions.CurrentVersion.Returns("1.0.0");
        _versions.AvailableReleases.Returns([]);
        var controller = Updates();

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await controller.SaveChannel(new SaveUpdateChannelRequest(null))));
        Assert.Equal(StatusCodes.Status200OK, StatusOf(await controller.SaveChannel(new SaveUpdateChannelRequest(true))));
        await _versions.Received(1).SetIncludePreviewReleasesAsync(true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Updates_StartIsBlockedWhenUnavailableOrAlreadyRunning()
    {
        var controller = Updates();
        _versions.UpdateBlockedReason.Returns("No compatible asset.");

        var blocked = Assert.IsType<ObjectResult>(controller.StartUpdate().Result);
        Assert.Equal(StatusCodes.Status409Conflict, blocked.StatusCode);
        Assert.Equal("No compatible asset.", Assert.IsType<ProblemDetails>(blocked.Value).Detail);
        _runner.DidNotReceive().TryStart();

        _versions.CanUserInitiateUpdate.Returns(true);
        _runner.TryStart().Returns(false, true);
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(controller.StartUpdate()));
        Assert.Equal(StatusCodes.Status202Accepted, StatusOf(controller.StartUpdate()));
    }

    [Fact]
    public async Task Updates_RecoveryRestoreGuardsState()
    {
        var controller = Updates();

        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.RestoreLatestRecovery()));

        _versions.HasRecoveryBundle.Returns(true);
        _runner.IsRunning.Returns(true);
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.RestoreLatestRecovery()));

        _runner.IsRunning.Returns(false);
        _versions.StartRestoreLatestRecoveryAsync(Arg.Any<CancellationToken>()).Returns(
            new UpdateStartResult { Started = false, Message = "Updater binaries are missing." },
            new UpdateStartResult { Started = true, Message = "Restoring." });
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(await controller.RestoreLatestRecovery()));
        Assert.Equal("Restoring.", ValueOf(await controller.RestoreLatestRecovery()).Message);
    }

    [Fact]
    public void Updates_FindLatestLogPicksNewestAllLog()
    {
        Assert.Null(UpdatesController.FindLatestLog(Path.Combine(_dir, "missing")));

        var older = new FileInfo(WriteFile("all_20260101.log"));
        older.LastWriteTimeUtc = DateTime.UtcNow.AddDays(-1);
        WriteFile("all_20260102.log");
        var otherKind = new FileInfo(WriteFile("errors_20260103.log"));
        otherKind.LastWriteTimeUtc = DateTime.UtcNow.AddDays(1);

        Assert.Equal("all_20260102.log", UpdatesController.FindLatestLog(_dir)?.Name);
    }

    [Fact]
    public void Updates_FindUpdaterLogPrefersUpdaterFolder()
    {
        Assert.Null(UpdatesController.FindUpdaterLog(_dir));

        var rootLog = new FileInfo(WriteFile("updater.log", "old"));
        rootLog.LastWriteTimeUtc = DateTime.UtcNow.AddDays(-1);
        Assert.Equal(rootLog.FullName, UpdatesController.FindUpdaterLog(_dir));

        Directory.CreateDirectory(Path.Combine(_dir, "Updater"));
        var updaterLog = WriteFile(Path.Combine("Updater", "updater.log"), "new");
        Assert.Equal(updaterLog, UpdatesController.FindUpdaterLog(_dir));
    }

    [Fact]
    public void Updates_ParseUpdaterLogGroupsRunsNewestFirst()
    {
        var text = string.Join("\r\n",
            "[2026-12-01T10:00:00.0000000Z] INF Updater started (operation=update).",
            "[2026-12-01T10:00:01.0000000Z] INF Update applied successfully.",
            "",
            "[2026-12-02T10:00:00.0000000Z] INF Updater started (operation=update).",
            "[2026-12-02T10:00:01.0000000Z] WRN Failed to remove stale file 'wwwroot/a.js': Access denied",
            "[2026-12-02T10:00:02.0000000Z] ERR Updater failed: System.IO.IOException: boom",
            "   at Program.Main()",
            "[2026-12-02T10:00:03.0000000Z] ERR Rollback completed.");

        var runs = UpdatesController.ParseUpdaterLog(text);

        Assert.Equal(2, runs.Count);
        var latest = runs[0];
        Assert.Equal(new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc), latest.StartedUtc);
        Assert.Equal(1, latest.WarningCount);
        Assert.Equal(2, latest.ErrorCount);
        Assert.Equal(4, latest.Entries.Count);
        Assert.Equal("Updater failed: System.IO.IOException: boom\n   at Program.Main()", latest.Entries[2].Message);
        Assert.Equal(0, runs[1].WarningCount + runs[1].ErrorCount);
    }

    [Fact]
    public void Updates_ParseUpdaterLogKeepsOnlyRecentRuns()
    {
        var lines = Enumerable.Range(0, UpdatesController.MaxUpdaterRuns + 5)
            .Select(i => $"[2026-12-01T10:00:{i:00}.0000000Z] INF Updater started (run {i}).");

        var runs = UpdatesController.ParseUpdaterLog(string.Join('\n', lines));

        Assert.Equal(UpdatesController.MaxUpdaterRuns, runs.Count);
        Assert.Equal($"Updater started (run {UpdatesController.MaxUpdaterRuns + 4}).", runs[0].Entries[0].Message);
    }

    [Fact]
    public async Task UpdateRunner_ReportsProgressAndRecordsOutcome()
    {
        var gate = new TaskCompletionSource<UpdateStartResult>();
        IProgress<UpdateProgressState>? reporter = null;
        _versions.StartManualUpdateAsync(Arg.Any<CancellationToken>(), Arg.Do<IProgress<UpdateProgressState>?>(p => reporter = p))
            .Returns(gate.Task);
        var runner = new ManualUpdateRunner(_versions, NullLogger<ManualUpdateRunner>.Instance);

        Assert.True(runner.TryStart());
        Assert.False(runner.TryStart());
        await WaitUntilAsync(() => reporter is not null);
        reporter!.Report(new UpdateProgressState("Downloading update package...", 150));
        Assert.Equal(new UpdateProgressState("Downloading update package...", 100), runner.Progress);

        gate.SetResult(new UpdateStartResult { Started = false, Message = "Verification failed." });
        await WaitUntilAsync(() => !runner.IsRunning);

        Assert.Null(runner.Progress);
        Assert.Equal((false, "Verification failed."), (runner.LastOutcome!.Started, runner.LastOutcome.Message));
        Assert.True(runner.TryStart());
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(10);
        }
    }

    #endregion
}
