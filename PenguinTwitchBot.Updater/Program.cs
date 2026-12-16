using System.IO.Compression;
using System.Text.Json;

namespace PenguinTwitchBot.Updater;

internal static class Program
{
    private const string RecoveryManifestName = "recovery-manifest.json";
    private const string OperationApply = "apply";
    private const string OperationRestore = "restore";
    private const int DefaultMaxRecoveryBundlesToKeep = 2;
    private static string? _logFilePath;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            var options = ParseArgs(args);
            if (options is null)
            {
                PrintUsage();
                return 2;
            }

            var appRoot = Path.GetFullPath(options.AppRoot);
            InitializeLogFile(appRoot);
            Log($"Updater started (operation={options.Operation}, target={options.TargetVersion ?? "unknown"}, parentPid={options.ParentPid}).");

            if (!Directory.Exists(appRoot))
            {
                Console.Error.WriteLine($"App root not found: {appRoot}");
                return 3;
            }

            if (string.Equals(options.Operation, OperationRestore, StringComparison.OrdinalIgnoreCase))
            {
                var recoveryZip = Path.GetFullPath(options.RecoveryZip!);
                if (!File.Exists(recoveryZip))
                {
                    Console.Error.WriteLine($"Recovery zip not found: {recoveryZip}");
                    return 4;
                }

                if (!await WaitForParentExitAsync(options.ParentPid, TimeSpan.FromSeconds(60)))
                {
                    Console.Error.WriteLine("Timed out waiting for the host process to exit.");
                    return 6;
                }

                RestoreFromRecoveryBundle(appRoot, recoveryZip);
                Log("Recovery restore completed successfully.");
                if (!string.IsNullOrWhiteSpace(options.RestartCommand))
                {
                    await StartProcessWithRetryAsync(options.RestartCommand, appRoot);
                }

                return 0;
            }

            var packagePath = Path.GetFullPath(options.PackagePath!);
            var recoveryRoot = Path.GetFullPath(options.RecoveryRoot!);

            if (!File.Exists(packagePath))
            {
                Console.Error.WriteLine($"Update package not found: {packagePath}");
                return 4;
            }

            Directory.CreateDirectory(recoveryRoot);

            var entries = ReadSafeEntries(packagePath);
            if (entries.Count == 0)
            {
                Console.Error.WriteLine("Update package has no files to apply.");
                return 5;
            }

            if (!await WaitForParentExitAsync(options.ParentPid, TimeSpan.FromSeconds(60)))
            {
                Console.Error.WriteLine("Timed out waiting for the host process to exit.");
                return 6;
            }

            var staleFiles = StaleFileCleaner.FindStaleFiles(appRoot, entries, LogWarning);
            Log($"Found {staleFiles.Count} stale file(s) from the previous install to remove.");

            var updateTag = options.TargetVersion ?? "unknown";
            var recoveryFile = Path.Combine(recoveryRoot, $"recovery-{DateTime.UtcNow:yyyyMMddHHmmss}-{updateTag}.zip");
            try
            {
                staleFiles = CreateRecoveryBundle(appRoot, entries, staleFiles, recoveryFile, options);
            }
            catch (Exception bundleEx)
            {
                Log($"Could not create the recovery bundle; nothing was changed: {bundleEx.Message}", isError: true);
                if (!string.IsNullOrWhiteSpace(options.RestartCommand))
                {
                    await StartProcessWithRetryAsync(options.RestartCommand!, appRoot);
                }

                return 8;
            }

            Console.WriteLine($"Recovery bundle created: {recoveryFile}");

            try
            {
                ApplyUpdate(packagePath, appRoot, entries, staleFiles);
            }
            catch (Exception applyEx)
            {
                Log($"Update failed, rolling back: {applyEx.Message}", isError: true);
                RestoreFromRecoveryBundle(appRoot, recoveryFile);
                Log("Rollback completed.", isError: true);
                if (!string.IsNullOrWhiteSpace(options.RestartCommand))
                {
                    await StartProcessWithRetryAsync(options.RestartCommand!, appRoot);
                }

                return 7;
            }

            Log("Update applied successfully.");

            try
            {
                StaleFileCleaner.WriteManifest(appRoot, entries);
            }
            catch (Exception ex)
            {
                LogWarning($"Failed to write {StaleFileCleaner.ManifestFileName}: {ex.Message}");
            }

            CleanupAppliedPackage(packagePath);
            PruneOldRecoveryBundles(recoveryRoot, recoveryFile, DefaultMaxRecoveryBundlesToKeep);

            if (!string.IsNullOrWhiteSpace(options.RestartCommand))
            {
                await StartProcessWithRetryAsync(options.RestartCommand!, appRoot);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Log($"Updater failed: {ex}", isError: true);
            return 1;
        }
    }

    private static void RestoreFromRecoveryBundle(string appRoot, string recoveryZip)
    {
        var restoreTemp = Path.Combine(Path.GetTempPath(), $"ptb-restore-{Guid.NewGuid():N}");
        Directory.CreateDirectory(restoreTemp);

        try
        {
            ExtractZipSafely(recoveryZip, restoreTemp);

            var manifestPath = Path.Combine(restoreTemp, RecoveryManifestName);
            if (!File.Exists(manifestPath))
            {
                throw new InvalidOperationException($"Recovery manifest not found in bundle: {RecoveryManifestName}");
            }

            var manifest = JsonSerializer.Deserialize<RecoveryManifest>(File.ReadAllText(manifestPath));
            if (manifest?.Files is null || manifest.Files.Count == 0)
            {
                throw new InvalidOperationException("Recovery manifest does not contain files to restore.");
            }

            foreach (var file in manifest.Files)
            {
                if (string.IsNullOrWhiteSpace(file.Path))
                {
                    continue;
                }

                var normalized = file.Path.Replace('\\', '/');
                if (normalized.StartsWith("/", StringComparison.Ordinal) || normalized.Contains("../", StringComparison.Ordinal) || normalized.Contains("..\\", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Unsafe recovery path: {file.Path}");
                }

                var sourcePath = GetSafeDestinationPath(restoreTemp, normalized.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(sourcePath))
                {
                    continue;
                }

                var destinationPath = GetSafeDestinationPath(appRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
                var destinationDir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrWhiteSpace(destinationDir))
                {
                    Directory.CreateDirectory(destinationDir);
                }

                File.Copy(sourcePath, destinationPath, overwrite: true);
            }

            var databaseDir = Path.Combine(restoreTemp, "database");
            if (Directory.Exists(databaseDir))
            {
                var destinationDbBackupDir = Path.Combine(appRoot, "Data", "backups");
                Directory.CreateDirectory(destinationDbBackupDir);

                foreach (var dbBackup in Directory.GetFiles(databaseDir, "*.zip", SearchOption.TopDirectoryOnly))
                {
                    var targetPath = Path.Combine(destinationDbBackupDir, Path.GetFileName(dbBackup));
                    File.Copy(dbBackup, targetPath, overwrite: true);
                }
            }
        }
        finally
        {
            if (Directory.Exists(restoreTemp))
            {
                Directory.Delete(restoreTemp, true);
            }
        }
    }

    private static void ApplyUpdate(string packagePath, string appRoot, IReadOnlyList<string> safeEntries, IReadOnlyList<string> staleFiles)
    {
        var staged = new List<(string Temp, string Dest)>();
        try
        {
            // Phase 1: extract and verify every file next to its destination; live files are untouched.
            using (var archive = ZipFile.OpenRead(packagePath))
            {
                foreach (var relativePath in safeEntries)
                {
                    var entry = archive.GetEntry(relativePath.Replace('\\', '/'));
                    if (entry is null)
                    {
                        continue;
                    }

                    GetSafeArchiveEntryPath(entry.FullName);

                    var destinationPath = GetSafeDestinationPath(appRoot, relativePath);
                    var destinationDir = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrWhiteSpace(destinationDir))
                    {
                        Directory.CreateDirectory(destinationDir);
                    }

                    var tempPath = destinationPath + ".ptbnew";
                    staged.Add((tempPath, destinationPath));
                    entry.ExtractToFile(tempPath, overwrite: true);

                    if (new FileInfo(tempPath).Length != entry.Length)
                    {
                        throw new InvalidDataException($"Size mismatch after extracting {relativePath}");
                    }
                }
            }

            // Phase 2: swap each file in with an atomic rename.
            foreach (var (temp, dest) in staged)
            {
                File.Move(temp, dest, overwrite: true);
            }

            // Phase 3: best-effort removal of files the previous install shipped that this package no longer contains.
            try
            {
                var removed = StaleFileCleaner.DeleteFiles(appRoot, staleFiles, LogWarning);
                var skipped = staleFiles.Count - removed;
                Log(skipped == 0
                    ? $"Removed {removed} stale file(s)."
                    : $"Removed {removed} of {staleFiles.Count} stale file(s); {skipped} could not be removed (see warnings above).");
            }
            catch (Exception ex)
            {
                LogWarning($"Stale file cleanup stopped early: {ex.Message}");
            }
        }
        finally
        {
            foreach (var (temp, _) in staged)
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
        }
    }

    /// <summary>
    /// Backs up every file the update overwrites (failure aborts the update) and, best-effort, the stale files it will
    /// remove. Returns the stale files that were backed up; only those are deleted so a rollback can restore them.
    /// </summary>
    private static List<string> CreateRecoveryBundle(string appRoot, IReadOnlyList<string> entries, IReadOnlyList<string> staleFiles, string outputZip, Options options)
    {
        using var recoveryArchive = ZipFile.Open(outputZip, ZipArchiveMode.Create);
        var manifest = new RecoveryManifest
        {
            SourceVersion = options.CurrentVersion ?? "unknown",
            TargetVersion = options.TargetVersion ?? "unknown",
            Rid = options.Rid ?? "unknown",
            CreatedUtc = DateTime.UtcNow,
            Files = []
        };

        bool AddToBundle(string relativePath)
        {
            var sourceFile = GetSafeDestinationPath(appRoot, relativePath);
            if (!File.Exists(sourceFile))
            {
                return false;
            }

            var archivePath = GetSafeArchiveEntryPath(relativePath.Replace(Path.DirectorySeparatorChar, '/'));
            recoveryArchive.CreateEntryFromFile(sourceFile, archivePath, CompressionLevel.Optimal);
            var fileInfo = new FileInfo(sourceFile);
            manifest.Files.Add(new RecoveryFile
            {
                Path = relativePath,
                Size = fileInfo.Length,
                LastWriteUtc = fileInfo.LastWriteTimeUtc
            });
            return true;
        }

        foreach (var relativePath in new HashSet<string>(entries, StringComparer.OrdinalIgnoreCase))
        {
            AddToBundle(relativePath);
        }

        var backedUpStale = new List<string>();
        foreach (var staleFile in staleFiles.Append(StaleFileCleaner.ManifestFileName))
        {
            try
            {
                if (AddToBundle(staleFile.Replace('/', Path.DirectorySeparatorChar)) && staleFile != StaleFileCleaner.ManifestFileName)
                {
                    backedUpStale.Add(staleFile);
                }
            }
            catch (Exception ex)
            {
                LogWarning($"Could not back up '{staleFile}', so it will be left in place: {ex.Message}");
            }
        }

        if (!string.IsNullOrWhiteSpace(options.DatabaseBackupPath) && File.Exists(options.DatabaseBackupPath))
        {
            var archivePath = GetSafeArchiveEntryPath($"database/{Path.GetFileName(options.DatabaseBackupPath)}");
            recoveryArchive.CreateEntryFromFile(options.DatabaseBackupPath, archivePath, CompressionLevel.Optimal);
            manifest.DatabaseBackup = options.DatabaseBackupPath;
        }

        var manifestEntry = recoveryArchive.CreateEntry(RecoveryManifestName, CompressionLevel.Optimal);
        using var stream = manifestEntry.Open();
        JsonSerializer.Serialize(stream, manifest, new JsonSerializerOptions { WriteIndented = true });
        return backedUpStale;
    }

    private static void CleanupAppliedPackage(string packagePath)
    {
        try
        {
            if (File.Exists(packagePath))
            {
                File.Delete(packagePath);
            }

            var checksumPath = packagePath + ".sha256";
            if (File.Exists(checksumPath))
            {
                File.Delete(checksumPath);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Warning: failed to remove applied update package '{packagePath}': {ex.Message}");
        }
    }

    private static void PruneOldRecoveryBundles(string recoveryRoot, string keepFilePath, int maxToKeep)
    {
        try
        {
            if (!Directory.Exists(recoveryRoot) || maxToKeep < 1)
            {
                return;
            }

            var fullKeepPath = Path.GetFullPath(keepFilePath);
            var bundles = Directory
                .GetFiles(recoveryRoot, "recovery-*.zip", SearchOption.TopDirectoryOnly)
                .Select(path => new FileInfo(path))
                .OrderByDescending(info => info.LastWriteTimeUtc)
                .ThenByDescending(info => info.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var kept = 0;
            foreach (var bundle in bundles)
            {
                var isCurrent = string.Equals(Path.GetFullPath(bundle.FullName), fullKeepPath, StringComparison.OrdinalIgnoreCase);
                if (isCurrent || kept < maxToKeep)
                {
                    kept++;
                    continue;
                }

                try
                {
                    bundle.Delete();
                    Console.WriteLine($"Pruned old recovery bundle: {bundle.Name}");
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Warning: failed to prune old recovery bundle '{bundle.Name}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Warning: failed to prune recovery bundles: {ex.Message}");
        }
    }

    private static List<string> ReadSafeEntries(string packagePath)
    {
        var entries = new List<string>();
        using var archive = ZipFile.OpenRead(packagePath);

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Name))
            {
                continue;
            }

            var normalized = GetSafeArchiveEntryPath(entry.FullName);

            if (normalized.StartsWith("Updater/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(normalized, "update-manifest.json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            entries.Add(normalized.Replace('/', Path.DirectorySeparatorChar));
        }

        return entries;
    }

    private static void ExtractZipSafely(string zipPath, string destinationRoot)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Name))
            {
                continue;
            }

            var relativePath = GetSafeArchiveEntryPath(entry.FullName).Replace('/', Path.DirectorySeparatorChar);
            var destinationPath = GetSafeDestinationPath(destinationRoot, relativePath);
            var destinationDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }

    private static string GetSafeArchiveEntryPath(string entryPath)
    {
        var normalized = entryPath.Replace('\\', '/');
        if (normalized.StartsWith("/", StringComparison.Ordinal) || normalized.Contains("../", StringComparison.Ordinal) || normalized.Contains("..\\", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unsafe entry path: {entryPath}");
        }

        return normalized;
    }

    private static string GetSafeDestinationPath(string rootPath, string relativePath)
    {
        var fullRoot = Path.GetFullPath(rootPath);
        var fullPath = Path.GetFullPath(Path.Combine(fullRoot, relativePath));

        var relativeFromRoot = Path.GetRelativePath(fullRoot, fullPath);
        if (Path.IsPathRooted(relativeFromRoot) ||
            relativeFromRoot.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            string.Equals(relativeFromRoot, "..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Resolved path escapes root: {relativePath}");
        }

        return fullPath;
    }

    private static void InitializeLogFile(string appRoot)
    {
        try
        {
            var updaterDir = Path.Combine(appRoot, "Updater");
            if (Directory.Exists(updaterDir))
            {
                _logFilePath = Path.Combine(updaterDir, "updater.log");
            }
            else if (Directory.Exists(appRoot))
            {
                _logFilePath = Path.Combine(appRoot, "updater.log");
            }

            if (_logFilePath != null)
            {
                try
                {
                    TrimLogFile(_logFilePath);
                }
                catch
                {
                    // A log that cannot be trimmed is still appended to.
                }
            }
        }
        catch
        {
            _logFilePath = null;
        }
    }

    private const long MaxLogBytes = 1024 * 1024;
    private const int KeptLogBytes = 512 * 1024;

    private static void TrimLogFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length <= MaxLogBytes)
        {
            return;
        }

        string tail;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            stream.Seek(-KeptLogBytes, SeekOrigin.End);
            using var reader = new StreamReader(stream);
            reader.ReadLine();
            tail = reader.ReadToEnd();
        }

        File.WriteAllText(path, tail);
    }

    private static void LogWarning(string message) => Log(message, isError: true, level: "WRN");

    private static void Log(string message, bool isError = false, string? level = null)
    {
        var line = $"[{DateTime.UtcNow:O}] {level ?? (isError ? "ERR" : "INF")} {message}";
        if (isError)
        {
            Console.Error.WriteLine(message);
        }
        else
        {
            Console.WriteLine(message);
        }

        if (!string.IsNullOrWhiteSpace(_logFilePath))
        {
            try
            {
                File.AppendAllText(_logFilePath, line + Environment.NewLine);
            }
            catch
            {
                // Ignore logging IO errors
            }
        }
    }

    private static async Task StartProcessWithRetryAsync(string commandLine, string workingDirectory)
    {
        const int maxAttempts = 6;
        Exception? lastException = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                StartProcess(commandLine, workingDirectory);
                Log($"Restart command launched successfully on attempt {attempt}: {commandLine}");
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                lastException = ex;
                var delaySeconds = attempt;
                LogWarning($"Restart attempt {attempt}/{maxAttempts} failed ({ex.Message}); retrying in {delaySeconds}s...");
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
            }
            catch (Exception ex)
            {
                lastException = ex;
            }
        }

        throw new InvalidOperationException($"Failed to launch restart command after {maxAttempts} attempts: {lastException?.Message}", lastException);
    }

    private static void StartProcess(string commandLine, string workingDirectory)
    {
        var tokens = SplitCommandLine(commandLine);
        if (tokens.Count == 0)
        {
            return;
        }

        var launchWorkingDirectory = Directory.Exists(workingDirectory)
            ? workingDirectory
            : Directory.GetCurrentDirectory();

        var isWindows = OperatingSystem.IsWindows();

        if (tokens.Count == 1)
        {
            var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tokens[0])
            {
                UseShellExecute = isWindows,
                WorkingDirectory = launchWorkingDirectory
            });
            if (proc is null)
            {
                throw new InvalidOperationException($"Process.Start returned null for '{tokens[0]}'.");
            }
            return;
        }

        var startInfo = new System.Diagnostics.ProcessStartInfo(tokens[0])
        {
            UseShellExecute = false,
            WorkingDirectory = launchWorkingDirectory
        };

        for (var i = 1; i < tokens.Count; i++)
        {
            startInfo.ArgumentList.Add(tokens[i]);
        }

        var started = System.Diagnostics.Process.Start(startInfo);
        if (started is null)
        {
            throw new InvalidOperationException($"Process.Start returned null for '{tokens[0]}'.");
        }
    }

    private static List<string> SplitCommandLine(string commandLine)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < commandLine.Length; i++)
        {
            var ch = commandLine[i];
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    private static Options? ParseArgs(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length - 1; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            map[args[i][2..]] = args[i + 1];
        }

        if (!map.TryGetValue("app-root", out var appRoot))
        {
            return null;
        }

        map.TryGetValue("operation", out var operation);
        operation = string.IsNullOrWhiteSpace(operation) ? OperationApply : operation;

        map.TryGetValue("package", out var package);
        map.TryGetValue("recovery-root", out var recoveryRoot);
        map.TryGetValue("recovery-zip", out var recoveryZip);

        if (string.Equals(operation, OperationApply, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(package) || string.IsNullOrWhiteSpace(recoveryRoot))
            {
                return null;
            }
        }
        else if (string.Equals(operation, OperationRestore, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(recoveryZip))
            {
                return null;
            }
        }
        else
        {
            return null;
        }

        map.TryGetValue("current-version", out var currentVersion);
        map.TryGetValue("target-version", out var targetVersion);
        map.TryGetValue("rid", out var rid);
        map.TryGetValue("database-backup", out var databaseBackupPath);
        map.TryGetValue("restart-command", out var restartCommand);
        map.TryGetValue("parent-pid", out var parentPidString);
        int? parentPid = int.TryParse(parentPidString, out var parsedParentPid) ? parsedParentPid : null;

        return new Options
        {
            Operation = operation,
            AppRoot = appRoot,
            PackagePath = package,
            RecoveryRoot = recoveryRoot,
            RecoveryZip = recoveryZip,
            CurrentVersion = currentVersion,
            TargetVersion = targetVersion,
            Rid = rid,
            DatabaseBackupPath = databaseBackupPath,
            RestartCommand = restartCommand,
            ParentPid = parentPid
        };
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Apply usage: PenguinTwitchBot.Updater --operation apply --app-root <path> --package <zip> --recovery-root <path> [--current-version <v>] [--target-version <v>] [--rid <rid>] [--database-backup <path>] [--restart-command <cmd>]");
        Console.WriteLine("Restore usage: PenguinTwitchBot.Updater --operation restore --app-root <path> --recovery-zip <zip>");
    }

    private sealed class Options
    {
        public string Operation { get; init; } = OperationApply;
        public string AppRoot { get; init; } = string.Empty;
        public string? PackagePath { get; init; }
        public string? RecoveryRoot { get; init; }
        public string? RecoveryZip { get; init; }
        public string? CurrentVersion { get; init; }
        public string? TargetVersion { get; init; }
        public string? Rid { get; init; }
        public string? DatabaseBackupPath { get; init; }
        public string? RestartCommand { get; init; }
        public int? ParentPid { get; init; }
    }

    private sealed class RecoveryManifest
    {
        public string SourceVersion { get; set; } = string.Empty;
        public string TargetVersion { get; set; } = string.Empty;
        public string Rid { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
        public string? DatabaseBackup { get; set; }
        public List<RecoveryFile> Files { get; set; } = [];
    }

    private sealed class RecoveryFile
    {
        public string Path { get; set; } = string.Empty;
        public long Size { get; set; }
        public DateTime LastWriteUtc { get; set; }
    }

    private static async Task<bool> WaitForParentExitAsync(int? parentPid, TimeSpan timeout)
    {
        if (parentPid is null || parentPid <= 0)
        {
            return true;
        }

        try
        {
            using var parent = System.Diagnostics.Process.GetProcessById(parentPid.Value);
            using var timeoutSource = new CancellationTokenSource(timeout);
            await parent.WaitForExitAsync(timeoutSource.Token);
            return true;
        }
        catch (ArgumentException)
        {
            return true;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
