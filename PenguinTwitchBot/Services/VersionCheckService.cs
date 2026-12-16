using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using PenguinTwitchBot.Bot.Core.Database;
using PenguinTwitchBot.Database.Bot.DatabaseTools;

namespace PenguinTwitchBot.Services;

public sealed class ReleaseInfo
{
    public string TagName { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Body { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public string? HtmlUrl { get; init; }
    public bool IsPreRelease { get; init; }
    public bool IsDraft { get; init; }
    public bool HasCompatibleAsset { get; init; }
}

public interface IVersionCheckService
{
    string CurrentVersion { get; }
    string? LatestVersion { get; }
    string? LatestReleaseNotes { get; }
    string? CurrentRid { get; }
    string? LatestUpdateAssetName { get; }
    string? LatestRecoveryBundleName { get; }
    bool HasRecoveryBundle { get; }
    bool IncludePreviewReleases { get; }
    bool CanUserInitiateUpdate { get; }
    string? UpdateBlockedReason { get; }
    bool IsUpToDate { get; }
    IReadOnlyList<ReleaseInfo> AvailableReleases { get; }
    Task<bool> RefreshNowAsync(CancellationToken cancellationToken = default);
    Task SetIncludePreviewReleasesAsync(bool value, CancellationToken cancellationToken = default);
    Task<UpdateStartResult> StartManualUpdateAsync(CancellationToken cancellationToken = default, IProgress<UpdateProgressState>? progress = null);
    Task<UpdateStartResult> StartRestoreLatestRecoveryAsync(CancellationToken cancellationToken = default);
    event Action? VersionStatusChanged;
}

public sealed record UpdateProgressState(string Message, int Percent);

public sealed class UpdateStartResult
{
    public bool Started { get; init; }
    public string Message { get; init; } = string.Empty;
}

public partial class VersionCheckService : BackgroundService, IVersionCheckService
{
    private static readonly Version BootstrapMinVersion = new(0, 2, 0);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<VersionCheckService> _logger;
    private readonly IDatabaseTools _databaseTools;
    private readonly IBackupTools _backupTools;
    private readonly IUpdateChannelSettingsService _updateChannelSettingsService;
    private readonly IHost _host;

    private string? _latestUpdateAssetUrl;
    private string? _latestUpdateChecksumUrl;
    private string? _latestUpdateDigest;
    private FileInfo? _latestRecoveryBundle;

    public event Action? VersionStatusChanged;

    public string CurrentVersion { get; } =
        Assembly.GetEntryAssembly()
                ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion
                ?.Split('+')[0]   // strip build metadata
        ?? "0.0.0";

    public string? LatestVersion { get; private set; }
    public string? LatestReleaseNotes { get; private set; }
    public string? LatestUpdateAssetName { get; private set; }
    public string? CurrentRid { get; } = DetectRid();
    public string? LatestRecoveryBundleName => _latestRecoveryBundle?.Name;
    public bool HasRecoveryBundle => _latestRecoveryBundle is not null;
    public bool IncludePreviewReleases { get; private set; }
    public IReadOnlyList<ReleaseInfo> AvailableReleases { get; private set; } = Array.Empty<ReleaseInfo>();

    internal bool RunsInContainer { get; init; } =
        string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase);

    // Set by the service file that packaging/linux/install.sh writes.
    private static string? SystemdUserUnit => Environment.GetEnvironmentVariable("PTB_SYSTEMD_USER_UNIT");

    public bool CanUserInitiateUpdate =>
        !IsUpToDate &&
        !string.IsNullOrWhiteSpace(_latestUpdateAssetUrl) &&
        string.IsNullOrWhiteSpace(UpdateBlockedReason);

    public string? UpdateBlockedReason
    {
        get
        {
            if (RunsInContainer)
            {
                return "This bot runs in Docker. To update it, pull the new image: docker compose pull && docker compose up -d";
            }

            if (CurrentVersion == "0.0.0")
            {
                return "Auto update is disabled for version 0.0.0.";
            }

            var parsedCurrent = ParseLooseVersion(CurrentVersion);
            if (parsedCurrent is null)
            {
                return "Current version format is not supported for auto update.";
            }

            if (parsedCurrent < BootstrapMinVersion)
            {
                return $"A one-time full install is required for versions older than v{BootstrapMinVersion}.";
            }

            if (string.IsNullOrWhiteSpace(CurrentRid))
            {
                return "Current platform is not supported by auto update.";
            }

            if (string.IsNullOrWhiteSpace(LatestVersion))
            {
                return "Unable to determine latest release.";
            }

            if (string.IsNullOrWhiteSpace(LatestUpdateAssetName) || string.IsNullOrWhiteSpace(_latestUpdateAssetUrl))
            {
                return "No compatible update package was found for this platform.";
            }

            return null;
        }
    }

    public bool IsUpToDate =>
        LatestVersion is null ||
        CurrentVersion == "0.0.0" ||
        string.Equals(CurrentVersion, LatestVersion, StringComparison.OrdinalIgnoreCase);

    public VersionCheckService(
        IHttpClientFactory httpClientFactory,
        ILogger<VersionCheckService> logger,
        IDatabaseTools databaseTools,
        IBackupTools backupTools,
        IUpdateChannelSettingsService updateChannelSettingsService,
        IHost host)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _databaseTools = databaseTools;
        _backupTools = backupTools;
        _updateChannelSettingsService = updateChannelSettingsService;
        _host = host;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Check immediately on startup, then every 6 hours
        await RefreshNowAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RefreshNowAsync(stoppingToken);
        }
    }

    public async Task<bool> RefreshNowAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            IncludePreviewReleases = await _updateChannelSettingsService.GetIncludePreviewReleasesAsync();

            var client = _httpClientFactory.CreateClient("GitHubRelease");
            var response = await client.GetAsync(
                "https://api.github.com/repos/Psychoboy/PenguinTwitchBot/releases?per_page=30",
                cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                // No releases published yet — not an error
                AvailableReleases = Array.Empty<ReleaseInfo>();
                ClearLatestRelease();
                VersionStatusChanged?.Invoke();
                return true;
            }

            response.EnsureSuccessStatusCode();

            var releases = await response.Content.ReadFromJsonAsync<GitHubRelease[]>(cancellationToken: cancellationToken);
            if (releases is null)
            {
                AvailableReleases = Array.Empty<ReleaseInfo>();
                ClearLatestRelease();
                VersionStatusChanged?.Invoke();
                return true;
            }

            var releaseList = new List<ReleaseInfo>();
            foreach (var r in releases)
            {
                if (r.Draft || string.IsNullOrWhiteSpace(r.TagName)) continue;

                var hasAsset = CheckHasCompatibleAsset(r);
                var ver = r.TagName.TrimStart('v');
                var title = !string.IsNullOrWhiteSpace(r.Name) ? r.Name : r.TagName;

                releaseList.Add(new ReleaseInfo
                {
                    TagName = r.TagName,
                    Version = ver,
                    Title = title,
                    Body = RemoveDownloadLinks(r.Body),
                    PublishedAt = r.PublishedAt,
                    HtmlUrl = r.HtmlUrl,
                    IsPreRelease = r.PreRelease,
                    IsDraft = r.Draft,
                    HasCompatibleAsset = hasAsset
                });
            }
            AvailableReleases = releaseList;

            var release = releases.FirstOrDefault(r => !r.Draft && (IncludePreviewReleases || !r.PreRelease));
            if (release?.TagName is not null)
            {
                LatestVersion = release.TagName.TrimStart('v');
                LatestReleaseNotes = RemoveDownloadLinks(release.Body);
                ResolveUpdateAsset(release);
                UpdateRecoveryCache();
                _logger.LogInformation("Version check: current={Current}, latest={Latest}, upToDate={UpToDate}, includePreviews={IncludePreviews}",
                    CurrentVersion, LatestVersion, IsUpToDate, IncludePreviewReleases);
                VersionStatusChanged?.Invoke();
            }
            else
            {
                ClearLatestRelease();
                VersionStatusChanged?.Invoke();
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to check latest version from GitHub.");
            return false;
        }
    }

    public async Task SetIncludePreviewReleasesAsync(bool value, CancellationToken cancellationToken = default)
    {
        await _updateChannelSettingsService.SetIncludePreviewReleasesAsync(value);
        IncludePreviewReleases = value;
        await RefreshNowAsync(cancellationToken);
    }

    public async Task<UpdateStartResult> StartManualUpdateAsync(CancellationToken cancellationToken = default, IProgress<UpdateProgressState>? progress = null)
    {
        progress?.Report(new UpdateProgressState("Checking for the latest release...", 0));
        await RefreshNowAsync(cancellationToken);

        if (!CanUserInitiateUpdate)
        {
            return new UpdateStartResult
            {
                Started = false,
                Message = UpdateBlockedReason ?? "Update cannot be started right now."
            };
        }

        try
        {
            progress?.Report(new UpdateProgressState("Preparing download and recovery folders...", 10));
            var appRoot = AppContext.BaseDirectory;
            var updatesDir = Path.Combine(appRoot, "Data", "updates", "downloads");
            var recoveryDir = Path.Combine(appRoot, "Data", "updates", "recovery");
            Directory.CreateDirectory(updatesDir);
            Directory.CreateDirectory(recoveryDir);
            PruneOldUpdateDownloads(updatesDir);
            PruneOldRecoveryBundles(recoveryDir, MaxRecoveryBundlesToKeep);

            var packageFileName = LatestUpdateAssetName!;
            var packagePath = Path.Combine(updatesDir, packageFileName);

            progress?.Report(new UpdateProgressState("Downloading update package...", 20));
            var client = _httpClientFactory.CreateClient("GitHubRelease");
            await using (var downloadStream = await client.GetStreamAsync(_latestUpdateAssetUrl!, cancellationToken))
            await using (var fileStream = File.Create(packagePath))
            {
                await downloadStream.CopyToAsync(fileStream, cancellationToken);
            }

            progress?.Report(new UpdateProgressState("Verifying downloaded package...", 50));
            if (!await VerifyDownloadedPackageAsync(packagePath, cancellationToken))
            {
                File.Delete(packagePath);
                return new UpdateStartResult
                {
                    Started = false,
                    Message = "Downloaded update package failed verification and was deleted."
                };
            }

            progress?.Report(new UpdateProgressState("Backing up the current database...", 70));
            await _databaseTools.Backup();

            string? latestDatabaseBackup = null;
            if (Directory.Exists(_backupTools.BackupDirectory))
            {
                latestDatabaseBackup = _backupTools
                    .GetBackupFiles(_backupTools.BackupDirectory)
                    .OrderByDescending(f => f.CreationTimeUtc)
                    .FirstOrDefault()
                    ?.FullName;
            }

                    progress?.Report(new UpdateProgressState("Launching the updater...", 90));
            var updaterRoot = Path.Combine(appRoot, "Updater");
            var updaterName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "PenguinTwitchBot.Updater.exe"
                : "PenguinTwitchBot.Updater";
            var bootstrapName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "PenguinTwitchBot.Updater.Bootstrap.exe"
                : "PenguinTwitchBot.Updater.Bootstrap";

            var updaterPath = Path.Combine(updaterRoot, updaterName);
            var bootstrapPath = Path.Combine(updaterRoot, bootstrapName);

            if (!File.Exists(updaterPath) || !File.Exists(bootstrapPath))
            {
                return new UpdateStartResult
                {
                    Started = false,
                    Message = "Updater binaries are missing. Install the latest full package first."
                };
            }

            var startInfo = CreateUpdaterStartInfo(bootstrapPath, updaterRoot, SystemdUserUnit);

            startInfo.ArgumentList.Add(updaterPath);
            startInfo.ArgumentList.Add("--app-root");
            startInfo.ArgumentList.Add(appRoot);
            startInfo.ArgumentList.Add("--package");
            startInfo.ArgumentList.Add(packagePath);
            startInfo.ArgumentList.Add("--recovery-root");
            startInfo.ArgumentList.Add(recoveryDir);
            startInfo.ArgumentList.Add("--parent-pid");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
            startInfo.ArgumentList.Add("--current-version");
            startInfo.ArgumentList.Add(CurrentVersion);
            startInfo.ArgumentList.Add("--target-version");
            startInfo.ArgumentList.Add(LatestVersion!);

            if (!string.IsNullOrWhiteSpace(CurrentRid))
            {
                startInfo.ArgumentList.Add("--rid");
                startInfo.ArgumentList.Add(CurrentRid!);
            }

            if (!string.IsNullOrWhiteSpace(latestDatabaseBackup) && File.Exists(latestDatabaseBackup))
            {
                startInfo.ArgumentList.Add("--database-backup");
                startInfo.ArgumentList.Add(latestDatabaseBackup);
            }

            var restartCommand = GetSystemdRestartCommand(SystemdUserUnit) ?? ResolveRestartCommand(appRoot);
            if (!string.IsNullOrWhiteSpace(restartCommand))
            {
                startInfo.ArgumentList.Add("--restart-command");
                startInfo.ArgumentList.Add(restartCommand);
            }

            if (!await LaunchUpdaterAsync(startInfo))
            {
                return new UpdateStartResult
                {
                    Started = false,
                    Message = "Failed to launch updater process."
                };
            }

            _ = Task.Run(async () =>
            
                await _host.StopAsync()
            , CancellationToken.None);

            return new UpdateStartResult
            {
                Started = true,
                Message = "Update started. The application is shutting down so the updater can apply changes."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start manual update.");
            return new UpdateStartResult
            {
                Started = false,
                Message = $"Failed to start update: {ex.Message}"
            };
        }
    }

    public async Task<UpdateStartResult> StartRestoreLatestRecoveryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var appRoot = AppContext.BaseDirectory;
            var updaterRoot = Path.Combine(appRoot, "Updater");
            var updaterName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "PenguinTwitchBot.Updater.exe"
                : "PenguinTwitchBot.Updater";
            var bootstrapName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "PenguinTwitchBot.Updater.Bootstrap.exe"
                : "PenguinTwitchBot.Updater.Bootstrap";

            var updaterPath = Path.Combine(updaterRoot, updaterName);
            var bootstrapPath = Path.Combine(updaterRoot, bootstrapName);
            if (!File.Exists(updaterPath) || !File.Exists(bootstrapPath))
            {
                return new UpdateStartResult
                {
                    Started = false,
                    Message = "Updater binaries are missing. Install the latest full package first."
                };
            }

            var latestRecovery = _latestRecoveryBundle;
            if (latestRecovery is null)
            {
                return new UpdateStartResult
                {
                    Started = false,
                    Message = "No recovery bundle was found."
                };
            }

            var startInfo = CreateUpdaterStartInfo(bootstrapPath, updaterRoot, SystemdUserUnit);

            startInfo.ArgumentList.Add(updaterPath);
            startInfo.ArgumentList.Add("--operation");
            startInfo.ArgumentList.Add("restore");
            startInfo.ArgumentList.Add("--app-root");
            startInfo.ArgumentList.Add(appRoot);
            startInfo.ArgumentList.Add("--parent-pid");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
            startInfo.ArgumentList.Add("--recovery-zip");
            startInfo.ArgumentList.Add(latestRecovery.FullName);
            if (GetSystemdRestartCommand(SystemdUserUnit) is { } restartCommand)
            {
                startInfo.ArgumentList.Add("--restart-command");
                startInfo.ArgumentList.Add(restartCommand);
            }

            if (!await LaunchUpdaterAsync(startInfo))
            {
                return new UpdateStartResult
                {
                    Started = false,
                    Message = "Failed to launch updater process."
                };
            }

            _ = Task.Run(async () =>
                await _host.StopAsync()
            , CancellationToken.None);

            return new UpdateStartResult
            {
                Started = true,
                Message = "Recovery restore started. The application is shutting down so files can be restored."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start recovery restore.");
            return new UpdateStartResult
            {
                Started = false,
                Message = $"Failed to start recovery restore: {ex.Message}"
            };
        }
    }

    private void ClearLatestRelease()
    {
        LatestVersion = null;
        LatestReleaseNotes = null;
        LatestUpdateAssetName = null;
        _latestUpdateAssetUrl = null;
        _latestUpdateChecksumUrl = null;
        _latestUpdateDigest = null;
    }

    private void ResolveUpdateAsset(GitHubRelease release)
    {
        LatestUpdateAssetName = null;
        _latestUpdateAssetUrl = null;
        _latestUpdateChecksumUrl = null;
        _latestUpdateDigest = null;

        if (string.IsNullOrWhiteSpace(CurrentRid) || string.IsNullOrWhiteSpace(release.TagName))
        {
            return;
        }

        var expectedPrefix = $"PenguinTwitchBot-{release.TagName}-";
        var expectedSuffix = $"-{CurrentRid}-update.zip";

        var asset = release.Assets.FirstOrDefault(a =>
            !string.IsNullOrWhiteSpace(a.Name) &&
            !string.IsNullOrWhiteSpace(a.BrowserDownloadUrl) &&
            a.Name.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase) &&
            a.Name.EndsWith(expectedSuffix, StringComparison.OrdinalIgnoreCase));

        if (asset is null)
        {
            return;
        }

        LatestUpdateAssetName = asset.Name;
        _latestUpdateAssetUrl = asset.BrowserDownloadUrl;
        _latestUpdateDigest = asset.Digest;

        var checksumAsset = release.Assets.FirstOrDefault(a =>
            !string.IsNullOrWhiteSpace(a.Name) &&
            !string.IsNullOrWhiteSpace(a.BrowserDownloadUrl) &&
            string.Equals(a.Name, $"{asset.Name}.sha256", StringComparison.OrdinalIgnoreCase));

        if (checksumAsset is not null)
        {
            _latestUpdateChecksumUrl = checksumAsset.BrowserDownloadUrl;
        }
    }

    private static string? DetectRid()
    {
        string os;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            os = "win";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            os = "linux";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            os = "osx";
        }
        else
        {
            return null;
        }

        var arch = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => null
        };

        if (arch is null)
        {
            return null;
        }

        return $"{os}-{arch}";
    }

    private static Version? ParseLooseVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var core = version.Trim().TrimStart('v');
        var separatorIndex = core.IndexOfAny(['-', '+']);
        if (separatorIndex >= 0)
        {
            core = core[..separatorIndex];
        }

        return Version.TryParse(core, out var parsed) ? parsed : null;
    }

    internal const int MaxRecoveryBundlesToKeep = 2;

    private void UpdateRecoveryCache()
    {
        var recoveryDir = Path.Combine(AppContext.BaseDirectory, "Data", "updates", "recovery");
        if (!Directory.Exists(recoveryDir))
        {
            _latestRecoveryBundle = null;
            return;
        }

        PruneOldRecoveryBundles(recoveryDir, MaxRecoveryBundlesToKeep);

        var latestPath = Directory
            .GetFiles(recoveryDir, "recovery-*.zip", SearchOption.TopDirectoryOnly)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();

        _latestRecoveryBundle = string.IsNullOrWhiteSpace(latestPath) ? null : new FileInfo(latestPath);
    }

    internal static int PruneOldRecoveryBundles(string recoveryDir, int maxToKeep = MaxRecoveryBundlesToKeep, ILogger? logger = null)
    {
        if (!Directory.Exists(recoveryDir) || maxToKeep < 1)
        {
            return 0;
        }

        var bundles = Directory
            .GetFiles(recoveryDir, "recovery-*.zip", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderByDescending(info => info.LastWriteTimeUtc)
            .ThenByDescending(info => info.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var deleted = 0;
        foreach (var stale in bundles.Skip(maxToKeep))
        {
            try
            {
                stale.Delete();
                deleted++;
                logger?.LogInformation("Pruned old recovery bundle {BundleName}", stale.Name);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Failed to prune old recovery bundle {BundleName}", stale.Name);
            }
        }

        return deleted;
    }

    internal static int PruneOldUpdateDownloads(string downloadsDir, ILogger? logger = null)
    {
        if (!Directory.Exists(downloadsDir))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var file in Directory.GetFiles(downloadsDir, "*", SearchOption.TopDirectoryOnly))
        {
            try
            {
                File.Delete(file);
                deleted++;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Failed to delete old update download {File}", file);
            }
        }

        return deleted;
    }

    internal static System.Diagnostics.ProcessStartInfo CreateUpdaterStartInfo(string bootstrapPath, string updaterRoot, string? systemdUnit)
    {
        var startInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = bootstrapPath,
            UseShellExecute = false,
            WorkingDirectory = updaterRoot
        };
        if (!string.IsNullOrWhiteSpace(systemdUnit))
        {
            // systemd ends everything a service started when the service stops, so the updater needs a unit of its own.
            startInfo.FileName = "systemd-run";
            foreach (var arg in (string[])["--user", "--collect", "--quiet", $"--working-directory={updaterRoot}", "--", bootstrapPath])
            {
                startInfo.ArgumentList.Add(arg);
            }
        }
        return startInfo;
    }

    private static string? GetSystemdRestartCommand(string? systemdUnit) =>
        string.IsNullOrWhiteSpace(systemdUnit) ? null : $"systemctl --user restart {QuoteArg(systemdUnit)}";

    private static async Task<bool> LaunchUpdaterAsync(System.Diagnostics.ProcessStartInfo startInfo)
    {
        using var process = System.Diagnostics.Process.Start(startInfo);
        if (process is null) return false;
        if (startInfo.FileName != "systemd-run") return true;

        // systemd-run returns as soon as the updater is running.
        await process.WaitForExitAsync();
        return process.ExitCode == 0;
    }

    // The release workflow puts these links above the notes; they mean nothing to someone who already has the bot.
    internal static string? RemoveDownloadLinks(string? notes) =>
        notes == null ? null : DownloadLinks().Replace(notes, string.Empty);

    [GeneratedRegex(@"\A\s*## Download\r?\n.*?^---[ \t]*(\r?\n)+", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex DownloadLinks();

    internal async Task<bool> VerifyDownloadedPackageAsync(string packagePath, CancellationToken cancellationToken)
    {
        const string sha256Prefix = "sha256:";
        if (_latestUpdateDigest?.StartsWith(sha256Prefix, StringComparison.OrdinalIgnoreCase) == true)
        {
            return await MatchesHashAsync(packagePath, _latestUpdateDigest[sha256Prefix.Length..], cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(_latestUpdateChecksumUrl))
        {
            _logger.LogWarning("No checksum asset was found for {Asset}", LatestUpdateAssetName);
            return false;
        }

        var checksumPath = packagePath + ".sha256";
        var client = _httpClientFactory.CreateClient("GitHubRelease");
        await using (var checksumStream = await client.GetStreamAsync(_latestUpdateChecksumUrl, cancellationToken))
        await using (var checksumFile = File.Create(checksumPath))
        {
            await checksumStream.CopyToAsync(checksumFile, cancellationToken);
        }

        var expectedHash = (await File.ReadAllTextAsync(checksumPath, cancellationToken)).Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(expectedHash))
        {
            File.Delete(checksumPath);
            _logger.LogWarning("Checksum file for {Asset} was empty or invalid", LatestUpdateAssetName);
            return false;
        }

        File.Delete(checksumPath);
        return await MatchesHashAsync(packagePath, expectedHash, cancellationToken);
    }

    private async Task<bool> MatchesHashAsync(string packagePath, string expectedHash, CancellationToken cancellationToken)
    {
        await using var package = File.OpenRead(packagePath);
        var actualHash = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(package, cancellationToken));
        if (string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase)) return true;

        _logger.LogWarning("Checksum mismatch for {Asset}", LatestUpdateAssetName);
        return false;
    }

    private static string? ResolveRestartCommand(string appRoot)
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
        {
            var processName = Path.GetFileName(processPath);
            if (!string.Equals(processName, "dotnet", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(processName, "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return QuoteArg(processPath);
            }
        }

        var appExecutableName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? "PenguinTwitchBot.exe"
            : "PenguinTwitchBot";
        var appExecutablePath = Path.Combine(appRoot, appExecutableName);
        if (File.Exists(appExecutablePath))
        {
            return QuoteArg(appExecutablePath);
        }

        var appDllPath = Path.Combine(appRoot, "PenguinTwitchBot.dll");
        return File.Exists(appDllPath) ? $"dotnet {QuoteArg(appDllPath)}" : null;
    }

    private static string QuoteArg(string value)
    {
        return $"\"{value.Replace("\"", "\\\"")}\"";
    }

    private bool CheckHasCompatibleAsset(GitHubRelease release)
    {
        if (string.IsNullOrWhiteSpace(CurrentRid) || string.IsNullOrWhiteSpace(release.TagName))
        {
            return false;
        }

        var expectedPrefix = $"PenguinTwitchBot-{release.TagName}-";
        var expectedSuffix = $"-{CurrentRid}-update.zip";

        return release.Assets.Any(a =>
            !string.IsNullOrWhiteSpace(a.Name) &&
            !string.IsNullOrWhiteSpace(a.BrowserDownloadUrl) &&
            a.Name.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase) &&
            a.Name.EndsWith(expectedSuffix, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("draft")]
        public bool Draft { get; set; }

        [JsonPropertyName("prerelease")]
        public bool PreRelease { get; set; }

        [JsonPropertyName("body")]
        public string? Body { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("published_at")]
        public DateTimeOffset? PublishedAt { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubReleaseAsset> Assets { get; set; } = [];
    }

    private sealed class GitHubReleaseAsset
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }

        [JsonPropertyName("digest")]
        public string? Digest { get; set; }
    }
}
