using PenguinTwitchBot.Helpers;
using System.Collections.Frozen;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PenguinTwitchBot.Database.Bot.Models;
using PiperSharp;
using PiperSharp.Models;

namespace PenguinTwitchBot.Bot.Commands.TTS;

public sealed class PiperVoiceIncompatibleException(string modelKey)
    : InvalidOperationException($"Piper voice model '{modelKey}' is incompatible with the Piper native engine: it contains multi-codepoint phonemes in phoneme_id_map.")
{
    public string ModelKey { get; } = modelKey;
}

public class PiperService(
    ILogger<PiperService> logger,
    Func<string, CancellationToken, Task<Stream>>? remoteFileFetcher = null,
    string? compatibilityCachePath = null) : IPiperService
{
    private const string HuggingFaceFileUrl = "https://huggingface.co/rhasspy/piper-voices/resolve/main/{0}?download=true";
    private const int CompatibilityScanParallelism = 4;
    private static readonly HttpClient RemoteClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly SemaphoreSlim _execLock = new(1, 1);
    private readonly SemaphoreSlim _modelLock = new(1, 1);
    private readonly SemaphoreSlim _compatibilityWriteLock = new(1, 1);
    private readonly ConcurrentDictionary<string, VoiceModel> _loadedModels = new();
    private readonly string _compatibilityCachePath = compatibilityCachePath ?? Path.Combine(PiperDirectory, "compatibility_cache.json");
    private readonly Lazy<ConcurrentDictionary<string, bool>> _knownCompatibility =
        new(() => LoadCompatibilityCache(compatibilityCachePath ?? Path.Combine(PiperDirectory, "compatibility_cache.json")));
    private readonly Func<string, CancellationToken, Task<Stream>> _fetchRemoteFile =
        remoteFileFetcher ?? ((path, ct) => RemoteClient.GetStreamAsync(string.Format(HuggingFaceFileUrl, path), ct));
    private int _scanRunning;

    private const string PinnedPiperReleaseVersion = "2023.11.14-2";
    private static readonly TimeSpan CatalogCacheTtl = TimeSpan.FromDays(7);
    private static readonly JsonSerializerOptions IndentedJsonOptions = new() { WriteIndented = true };

    private static readonly FrozenDictionary<string, string> PiperArchiveSha256 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["piper_linux_x86_64.tar.gz"] = "a50cb45f355b7af1f6d758c1b360717877ba0a398cc8cbe6d2a7a3a26e225992",
        ["piper_linux_aarch64.tar.gz"] = "fea0fd2d87c54dbc7078d0f878289f404bd4d6eea6e7444a77835d1537ab88eb",
        ["piper_windows_amd64.zip"] = "f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea",
        ["piper_macos_x64.tar.gz"] = "ced85c0a3df13945b1e623b878a48fdc2854d5c485b4b67f62857cf551deaf8b",
        ["piper_macos_aarch64.tar.gz"] = "6b1eb03b3735946cb35216e063e7eebcc33a6bbf5dd96ec0217959bf1cdcb0cc"
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static string GetExpectedArchiveName()
    {
        if (OperatingSystem.IsWindows())
        {
            return "piper_windows_amd64.zip";
        }
        if (OperatingSystem.IsLinux())
        {
            return RuntimeInformation.OSArchitecture == Architecture.Arm64
                ? "piper_linux_aarch64.tar.gz"
                : "piper_linux_x86_64.tar.gz";
        }
        if (OperatingSystem.IsMacOS())
        {
            return RuntimeInformation.OSArchitecture == Architecture.Arm64
                ? "piper_macos_aarch64.tar.gz"
                : "piper_macos_x64.tar.gz";
        }
        return string.Empty;
    }

    private static string PiperDirectory => ResolvePiperDirectory();
    private static string PiperModelsDirectory => Path.Combine(PiperDirectory, "models");
    private static string CatalogCachePath => Path.Combine(PiperDirectory, "catalog_cache.json");

    private static string ResolvePiperDirectory()
    {
        // 1. Check direct Data/piper from current directory
        var current = Path.Combine(Directory.GetCurrentDirectory(), "Data", "piper");
        if (Directory.Exists(current)) return current;

        // 2. Check PenguinTwitchBot/Data/piper from current directory (e.g. running from repo root)
        var repoCandidate = Path.Combine(Directory.GetCurrentDirectory(), "PenguinTwitchBot", "Data", "piper");
        if (Directory.Exists(repoCandidate)) return repoCandidate;

        // 3. Search up from AppContext.BaseDirectory
        var search = AppContext.BaseDirectory;
        for (var i = 0; i < 10; i++)
        {
            var candidate = Path.Combine(search, "Data", "piper");
            if (Directory.Exists(candidate)) return candidate;
            var projectCandidate = Path.Combine(search, "PenguinTwitchBot", "Data", "piper");
            if (Directory.Exists(projectCandidate)) return projectCandidate;
            var parent = Directory.GetParent(search);
            if (parent == null) break;
            search = parent.FullName;
        }

        return current;
    }

    private static string PiperExecutablePath
    {
        get
        {
            var exeName = OperatingSystem.IsWindows() ? "piper.exe" : "piper";
            // 1. Check extracted archive subdirectory (e.g. Data/piper/piper/piper)
            var subPath = Path.Combine(PiperDirectory, "piper", exeName);
            if (File.Exists(subPath)) return subPath;

            // 2. Check directly in PiperDirectory (e.g. Data/piper/piper)
            var directPath = Path.Combine(PiperDirectory, exeName);
            if (File.Exists(directPath)) return directPath;

            return subPath;
        }
    }

    public async Task<bool> EnsurePiperExecutableAsync()
    {
        if (File.Exists(PiperExecutablePath))
        {
            EnsureExecutablePermissions();
            return true;
        }

        await _execLock.WaitAsync();
        try
        {
            if (File.Exists(PiperExecutablePath))
            {
                EnsureExecutablePermissions();
                return true;
            }

            Directory.CreateDirectory(PiperDirectory);
            Directory.CreateDirectory(PiperModelsDirectory);

            // Clean up any incomplete extraction to avoid File.Copy IOException
            var subDir = Path.Combine(PiperDirectory, "piper");
            if (Directory.Exists(subDir))
            {
                try
                {
                    Directory.Delete(subDir, recursive: true);
                }
                catch (Exception ex)
                {
                    // Best-effort cleanup of incomplete extraction directory
                    logger.LogWarning(ex, "Failed to clean up temporary directory '{Directory}' before extraction.", subDir);
                }
            }

            logger.LogInformation("Downloading Piper executable (version {Version}) to {Directory}...", PinnedPiperReleaseVersion, PiperDirectory);
            using var downloadStream = await PiperDownloader.DownloadPiper(version: PinnedPiperReleaseVersion);
            using var memoryStream = new MemoryStream();
            await downloadStream.CopyToAsync(memoryStream);
            var archiveBytes = memoryStream.ToArray();

            var archiveName = GetExpectedArchiveName();
            if (!PiperArchiveSha256.TryGetValue(archiveName, out var expectedDigest))
            {
                logger.LogError("No trusted Piper checksum configured for platform archive '{ArchiveName}'.", archiveName);
                return false;
            }

            var actualDigest = Convert.ToHexStringLower(SHA256.HashData(archiveBytes));
            if (!string.Equals(actualDigest, expectedDigest, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogError("Piper download checksum verification failed for '{ArchiveName}'. Expected {Expected}, got {Actual}",
                    archiveName, expectedDigest, actualDigest);
                return false;
            }

            memoryStream.Position = 0;
            memoryStream.ExtractPiper(PiperDirectory);
            EnsureExecutablePermissions();

            var success = File.Exists(PiperExecutablePath);
            if (success)
            {
                logger.LogInformation("Piper executable ready at {Path}", PiperExecutablePath);
            }
            else
            {
                logger.LogError("Piper executable not found after extraction at {Path}", PiperExecutablePath);
            }
            return success;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download and extract Piper executable.");
            return false;
        }
        finally
        {
            _execLock.Release();
        }
    }

    private static void EnsureExecutablePermissions()
    {
        if (!OperatingSystem.IsWindows())
        {
            var dir = Path.GetDirectoryName(PiperExecutablePath);
            if (dir != null && Directory.Exists(dir))
            {
                foreach (var binName in new[] { "piper", "piper_phonemize", "espeak-ng" })
                {
                    var p = Path.Combine(dir, binName);
                    if (File.Exists(p))
                    {
                        try
                        {
                            File.SetUnixFileMode(p,
                                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                        }
                        catch
                        {
                            // Ignore permission error if not supported
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Resolves the directory that contains a fully-valid model bundle (ONNX + config + model.json).
    /// Only returns the nested per-key directory when the bundle is complete; otherwise falls back to
    /// the flat models directory. This path is used for synthesis and must point at complete artifacts.
    /// </summary>
    private static string GetModelDirectory(string modelKey)
    {
        var nestedDir = Path.Combine(PiperModelsDirectory, modelKey);
        if (IsValidModelBundle(nestedDir, modelKey))
        {
            return nestedDir;
        }
        return PiperModelsDirectory;
    }

    /// <summary>
    /// Returns the best available path to the model's ONNX config file (.onnx.json) for
    /// compatibility inspection, checking partial nested downloads before the flat layout.
    /// This is intentionally separate from GetModelDirectory so compatibility can be checked
    /// even for partially-downloaded models without directing synthesis to an incomplete bundle.
    /// </summary>
    private static string? GetModelConfigPath(string modelKey)
    {
        // Prefer a nested per-key directory (even partially downloaded) for config inspection
        var nestedConfig = Path.Combine(PiperModelsDirectory, modelKey, $"{modelKey}.onnx.json");
        if (File.Exists(nestedConfig)) return nestedConfig;

        // Fall back to flat layout
        var flatConfig = Path.Combine(PiperModelsDirectory, $"{modelKey}.onnx.json");
        if (File.Exists(flatConfig)) return flatConfig;

        return null;
    }

    public bool IsModelDownloaded(string modelKey)
    {
        var nestedDir = Path.Combine(PiperModelsDirectory, modelKey);
        if (IsValidModelBundle(nestedDir, modelKey)) return true;

        if (IsValidModelBundle(PiperModelsDirectory, modelKey)) return true;

        return false;
    }

    public bool IsModelCompatible(string modelKey)
    {
        var configPath = GetModelConfigPath(modelKey);

        // Config not found: if model is downloaded it should have a config — treat as incompatible to be safe
        if (configPath == null)
        {
            if (IsModelDownloaded(modelKey)) return false;
            return !_knownCompatibility.Value.TryGetValue(modelKey, out var compatible) || compatible;
        }

        return !HasMultiCodepointPhonemes(configPath);
    }

    internal static bool HasMultiCodepointPhonemes(string onnxJsonPath)
    {
        if (!File.Exists(onnxJsonPath)) return false;

        try
        {
            using var stream = File.OpenRead(onnxJsonPath);
            using var doc = JsonDocument.Parse(stream);
            return HasMultiCodepointPhonemes(doc);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return false;
        }
    }

    internal static bool HasMultiCodepointPhonemes(JsonDocument config) =>
        config.RootElement.TryGetProperty("phoneme_id_map", out var map)
        && map.ValueKind == JsonValueKind.Object
        && map.EnumerateObject().Any(prop => prop.Name.EnumerateRunes().Count() > 1);

    internal async Task<bool?> CheckRemoteCompatibilityAsync(VoiceModel model, CancellationToken cancellationToken = default)
    {
        if (_knownCompatibility.Value.TryGetValue(model.Key, out var known)) return known;

        var configPath = model.Files?.Keys.FirstOrDefault(k => k.EndsWith(".onnx.json", StringComparison.OrdinalIgnoreCase));
        if (configPath is null) return null;

        await using var stream = await _fetchRemoteFile(configPath, cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var compatible = !HasMultiCodepointPhonemes(doc);
        await RecordCompatibilityAsync(model.Key, compatible);
        return compatible;
    }

    internal async Task ScanCatalogCompatibilityAsync(IReadOnlyDictionary<string, VoiceModel> catalog, CancellationToken cancellationToken = default)
    {
        var pending = catalog.Values
            .Where(m => !_knownCompatibility.Value.ContainsKey(m.Key) && GetModelConfigPath(m.Key) is null)
            .ToList();
        if (pending.Count == 0) return;

        logger.LogInformation("Checking {Count} Piper voices for engine compatibility...", pending.Count);
        await Parallel.ForEachAsync(
            pending,
            new ParallelOptions { MaxDegreeOfParallelism = CompatibilityScanParallelism, CancellationToken = cancellationToken },
            async (model, ct) =>
            {
                try
                {
                    await CheckRemoteCompatibilityAsync(model, ct);
                }
                catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
                {
                    logger.LogDebug(ex, "Could not check Piper voice '{ModelKey}' for compatibility.", model.Key);
                }
            });

        var incompatible = pending.Count(m => _knownCompatibility.Value.TryGetValue(m.Key, out var ok) && !ok);
        logger.LogInformation("Piper compatibility check finished: {Incompatible} of {Count} voices cannot be used.", incompatible, pending.Count);
    }

    private void StartCatalogCompatibilityScan(IReadOnlyDictionary<string, VoiceModel>? catalog)
    {
        if (Interlocked.CompareExchange(ref _scanRunning, 1, 0) != 0) return;

        _ = Task.Run(async () =>
        {
            try
            {
                catalog ??= await PiperDownloader.GetHuggingFaceModelList();
                if (catalog is { Count: > 0 }) await ScanCatalogCompatibilityAsync(catalog);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Checking Piper voices for compatibility failed.");
            }
            finally
            {
                Interlocked.Exchange(ref _scanRunning, 0);
            }
        });
    }

    private bool HasUncheckedVoices(IEnumerable<PiperVoiceInfo> voices) =>
        voices.Any(v => !_knownCompatibility.Value.ContainsKey(v.Key) && GetModelConfigPath(v.Key) is null);

    private async Task RecordCompatibilityAsync(string modelKey, bool compatible)
    {
        _knownCompatibility.Value[modelKey] = compatible;
        await _compatibilityWriteLock.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_compatibilityCachePath)!);
            var snapshot = new SortedDictionary<string, bool>(_knownCompatibility.Value, StringComparer.OrdinalIgnoreCase);
            await File.WriteAllTextAsync(_compatibilityCachePath, JsonSerializer.Serialize(snapshot, IndentedJsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not save the Piper compatibility cache.");
        }
        finally
        {
            _compatibilityWriteLock.Release();
        }
    }

    private static ConcurrentDictionary<string, bool> LoadCompatibilityCache(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var stored = JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(path));
                if (stored is not null) return new ConcurrentDictionary<string, bool>(stored, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
        }

        return new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsValidModelBundle(string directory, string modelKey)
    {
        if (!Directory.Exists(directory)) return false;

        var onnxPath = Path.Combine(directory, $"{modelKey}.onnx");
        var onnxJsonPath = Path.Combine(directory, $"{modelKey}.onnx.json");
        var modelJsonPath = Path.Combine(directory, "model.json");

        return File.Exists(onnxPath) && File.Exists(onnxJsonPath) && File.Exists(modelJsonPath);
    }

    public IReadOnlyList<PiperCachedModel> GetCachedModels()
    {
        if (!Directory.Exists(PiperModelsDirectory)) return [];

        var models = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in Directory.EnumerateDirectories(PiperModelsDirectory))
        {
            var key = Path.GetFileName(dir);
            if (!File.Exists(Path.Combine(dir, $"{key}.onnx"))) continue;
            models[key] = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        }

        foreach (var onnx in Directory.EnumerateFiles(PiperModelsDirectory, "*.onnx"))
        {
            var key = Path.GetFileNameWithoutExtension(onnx);
            if (models.ContainsKey(key)) continue;
            var config = onnx + ".json";
            models[key] = new FileInfo(onnx).Length + (File.Exists(config) ? new FileInfo(config).Length : 0);
        }

        return models.Select(m => new PiperCachedModel(m.Key, m.Value)).OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public PiperModelDeleteResult DeleteModel(string modelKey)
    {
        if (!IsSafeModelKey(modelKey)) return PiperModelDeleteResult.InvalidKey;

        _modelLock.Wait();
        try
        {
            var nestedDir = Path.Combine(PiperModelsDirectory, modelKey);
            var flatFiles = new[] { $"{modelKey}.onnx", $"{modelKey}.onnx.json" }
                .Select(f => Path.Combine(PiperModelsDirectory, f))
                .Where(File.Exists)
                .ToList();

            if (!Directory.Exists(nestedDir) && flatFiles.Count == 0) return PiperModelDeleteResult.NotFound;

            if (Directory.Exists(nestedDir)) Directory.Delete(nestedDir, recursive: true);
            foreach (var file in flatFiles) File.Delete(file);
            _loadedModels.TryRemove(modelKey, out _);
            logger.LogInformation("Deleted cached Piper model {ModelKey}", LogSanitizer.Clean(modelKey));
            return PiperModelDeleteResult.Deleted;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete Piper model {ModelKey}; it may be in use.", LogSanitizer.Clean(modelKey));
            return PiperModelDeleteResult.InUse;
        }
        finally
        {
            _modelLock.Release();
        }
    }

    private static bool IsSafeModelKey(string modelKey) =>
        !string.IsNullOrWhiteSpace(modelKey)
        && !modelKey.Contains("..", StringComparison.Ordinal)
        && modelKey.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')
        && char.IsAsciiLetterOrDigit(modelKey[0]);

    public async Task<bool> DownloadVoiceAsync(string modelKey)
    {
        if (IsModelDownloaded(modelKey)) return true;

        await _modelLock.WaitAsync();
        try
        {
            if (IsModelDownloaded(modelKey)) return true;

            Directory.CreateDirectory(PiperModelsDirectory);
            logger.LogInformation("Downloading Piper voice model '{ModelKey}' to {Directory}...", LogSanitizer.Clean(modelKey), PiperModelsDirectory);
            var model = await PiperDownloader.GetModelByKey(modelKey);
            if (model == null)
            {
                logger.LogError("Piper voice model '{ModelKey}' not found.", LogSanitizer.Clean(modelKey));
                return false;
            }

            if (await TryCheckRemoteCompatibilityAsync(model) == false)
            {
                logger.LogWarning("Skipped downloading Piper voice model '{ModelKey}' because it is not compatible with the Piper engine.", LogSanitizer.Clean(modelKey));
                return false;
            }

            model = await model.DownloadModel(PiperModelsDirectory);
            _loadedModels[modelKey] = model;
            logger.LogInformation("Successfully downloaded Piper voice model '{ModelKey}'.", LogSanitizer.Clean(modelKey));
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download Piper voice model '{ModelKey}'.", LogSanitizer.Clean(modelKey));
            return false;
        }
        finally
        {
            _modelLock.Release();
        }
    }

    private async Task<bool?> TryCheckRemoteCompatibilityAsync(VoiceModel model)
    {
        try
        {
            return await CheckRemoteCompatibilityAsync(model);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogDebug(ex, "Could not pre-check Piper voice '{ModelKey}'; downloading it to check locally.", model.Key);
            return null;
        }
    }

    public async Task<IReadOnlyList<PiperVoiceInfo>> GetVoicesAsync()
    {
        List<PiperVoiceInfo>? staleCache = null;

        // Try reading cached catalog
        if (File.Exists(CatalogCachePath))
        {
            try
            {
                var fileInfo = new FileInfo(CatalogCachePath);
                var isFresh = DateTime.UtcNow - fileInfo.LastWriteTimeUtc < CatalogCacheTtl;
                var json = await File.ReadAllTextAsync(CatalogCachePath);
                var cached = JsonSerializer.Deserialize<List<PiperVoiceInfo>>(json);
                if (cached is { Count: > 0 })
                {
                    if (isFresh)
                    {
                        foreach (var v in cached)
                        {
                            v.IsDownloaded = IsModelDownloaded(v.Key);
                        }
                        if (HasUncheckedVoices(cached)) StartCatalogCompatibilityScan(null);
                        return cached;
                    }

                    // Keep expired cache as fallback if refresh fails
                    staleCache = cached;
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to read cached Piper voices catalog.");
            }
        }

        // Fetch from Hugging Face
        try
        {
            logger.LogInformation("Fetching fresh Piper voice catalogue from Hugging Face...");
            var hfModels = await PiperDownloader.GetHuggingFaceModelList();
            if (hfModels != null && hfModels.Count > 0)
            {
                var voices = new List<PiperVoiceInfo>();
                foreach (var (key, _) in hfModels)
                {
                    voices.Add(ParseModelKey(key));
                }

                // Save to cache
                Directory.CreateDirectory(PiperDirectory);
                var serialized = JsonSerializer.Serialize(voices, IndentedJsonOptions);
                await File.WriteAllTextAsync(CatalogCachePath, serialized);
                if (HasUncheckedVoices(voices)) StartCatalogCompatibilityScan(hfModels);
                return voices;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to fetch Piper voices from Hugging Face. Falling back to cached/built-in list.");
        }

        // If refreshing failed, fall back to stale cache if available
        if (staleCache is { Count: > 0 })
        {
            foreach (var v in staleCache)
            {
                v.IsDownloaded = IsModelDownloaded(v.Key);
            }
            return staleCache;
        }

        // Built-in fallback list of popular Piper models if Hugging Face cannot be reached and no cache exists
        var fallbackVoices = new List<PiperVoiceInfo>();
        var fallbackKeys = new[]
        {
            "en_US-lessac-medium", "en_US-lessac-low", "en_US-lessac-high",
            "en_US-amy-medium", "en_US-amy-low",
            "en_US-danny-low", "en_US-ryan-medium", "en_US-ryan-low",
            "en_GB-alan-medium", "en_GB-alan-low",
            "en_GB-alba-medium", "en_GB-cori-medium",
            "fr_FR-siwis-medium", "de_DE-thorsten-medium",
            "es_ES-carlfm-medium", "it_IT-riccardo-medium"
        };

        foreach (var key in fallbackKeys)
        {
            fallbackVoices.Add(ParseModelKey(key));
        }

        return fallbackVoices;
    }

    private PiperVoiceInfo ParseModelKey(string key)
    {
        // Key format: {language}_{region}-{name}-{quality}
        // e.g. en_US-lessac-medium
        var parts = key.Split('-');
        var langPart = parts.Length > 0 ? parts[0].Replace('_', '-') : "en-US";
        var namePart = parts.Length > 1 ? parts[1] : key;
        var qualityPart = parts.Length > 2 ? parts[2] : "medium";

        // Format friendly name: e.g. "lessac (medium)"
        var friendlyName = $"{namePart} ({qualityPart})";

        return new PiperVoiceInfo
        {
            Key = key,
            Name = friendlyName,
            LanguageCode = langPart,
            Quality = qualityPart,
            Sex = BaseVoice.SexType.None,
            IsDownloaded = IsModelDownloaded(key)
        };
    }

    public async Task<byte[]> SynthesizeAsync(string message, string modelKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (!await EnsurePiperExecutableAsync())
            throw new InvalidOperationException("Piper executable could not be initialized.");

        if (!IsModelCompatible(modelKey))
            throw new PiperVoiceIncompatibleException(modelKey);

        if (!await DownloadVoiceAsync(modelKey))
        {
            if (!IsModelCompatible(modelKey)) throw new PiperVoiceIncompatibleException(modelKey);
            throw new InvalidOperationException($"Piper voice model '{modelKey}' is not available.");
        }

        var modelDir = GetModelDirectory(modelKey);
        var onnxPath = Path.Combine(modelDir, $"{modelKey}.onnx");
        var configPath = Path.Combine(modelDir, $"{modelKey}.onnx.json");

        if (!File.Exists(onnxPath))
            throw new FileNotFoundException($"Piper ONNX model file not found at '{onnxPath}'.", onnxPath);

        if (File.Exists(configPath) && HasMultiCodepointPhonemes(configPath))
            throw new PiperVoiceIncompatibleException(modelKey);

        logger.LogInformation("Inferring Piper speech for voice '{ModelKey}'...", LogSanitizer.Clean(modelKey));

        // Write to a temp file instead of stdout to avoid Windows C-runtime text-mode
        // translation which corrupts binary WAV data (\n → \r\n in the child process output).
        var tempWavPath = Path.Combine(Path.GetTempPath(), $"piper_{Guid.NewGuid():N}.wav");
        var startInfo = BuildPiperStartInfo(onnxPath, configPath, tempWavPath);
        var audioBytes = await RunPiperAsync(startInfo, message, modelKey, tempWavPath);

        logger.LogInformation("Piper successfully synthesized {ByteCount} bytes for voice '{ModelKey}'.", audioBytes.Length, LogSanitizer.Clean(modelKey));
        return audioBytes;
    }

    private ProcessStartInfo BuildPiperStartInfo(string onnxPath, string configPath, string outputWavPath)
    {
        var workingDir = Path.GetDirectoryName(PiperExecutablePath) ?? PiperDirectory;

        var startInfo = new ProcessStartInfo
        {
            FileName = PiperExecutablePath,
            WorkingDirectory = workingDir,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false)
        };

        startInfo.ArgumentList.Add("-m");
        startInfo.ArgumentList.Add(onnxPath);
        if (File.Exists(configPath))
        {
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(configPath);
        }
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add(outputWavPath); // temp file avoids Windows text-mode stdout corruption
        startInfo.ArgumentList.Add("-q");

        // Ensure the runtime linker finds sibling native libraries (.so / .dylib)
        PrependToEnv(startInfo, "PATH", workingDir, Path.PathSeparator.ToString());
        if (OperatingSystem.IsLinux())
            PrependToEnv(startInfo, "LD_LIBRARY_PATH", workingDir, ":");
        else if (OperatingSystem.IsMacOS())
            PrependToEnv(startInfo, "DYLD_LIBRARY_PATH", workingDir, ":");

        return startInfo;
    }

    private static void PrependToEnv(ProcessStartInfo info, string variable, string value, string separator)
    {
        var existing = Environment.GetEnvironmentVariable(variable) ?? string.Empty;
        if (!existing.Contains(value))
            info.Environment[variable] = string.IsNullOrEmpty(existing) ? value : $"{value}{separator}{existing}";
    }

    private async Task<byte[]> RunPiperAsync(ProcessStartInfo startInfo, string message, string modelKey, string outputWavPath)
    {
        try
        {
            using var process = new Process { StartInfo = startInfo };
            process.Start();

            var stderrTask = process.StandardError.ReadToEndAsync();

            // Close stdin after writing so piper knows input is done
            await process.StandardInput.WriteLineAsync(message);
            process.StandardInput.Close();

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try
            {
                await process.WaitForExitAsync(cts.Token);
                await stderrTask;
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to terminate timed out Piper process for voice '{ModelKey}'.", LogSanitizer.Clean(modelKey));
                }
                try { await stderrTask; } catch { /* Ignore drain errors on timeout */ }
                logger.LogError("Piper synthesis timed out after 60 seconds for voice '{ModelKey}'.", LogSanitizer.Clean(modelKey));
                throw new TimeoutException($"Piper synthesis timed out for voice '{modelKey}'.");
            }

            var stderr = stderrTask.Result;
            if (process.ExitCode != 0)
            {
                logger.LogError("Piper process exited with code {ExitCode} for voice '{ModelKey}'. Stderr: {Error}",
                    process.ExitCode, LogSanitizer.Clean(modelKey), LogSanitizer.Clean(stderr.Trim()));
                throw new InvalidOperationException($"Piper process failed (exit {process.ExitCode}): {stderr.Trim()}");
            }

            if (!File.Exists(outputWavPath))
            {
                logger.LogError("Piper produced no output file for voice '{ModelKey}'. Stderr: {Error}", LogSanitizer.Clean(modelKey), LogSanitizer.Clean(stderr.Trim()));
                throw new InvalidOperationException($"Piper produced no output file: {stderr.Trim()}");
            }

            var audioBytes = await File.ReadAllBytesAsync(outputWavPath);
            if (audioBytes.Length <= 44)
            {
                logger.LogError("Piper produced empty audio ({ByteCount} bytes) for voice '{ModelKey}'. Stderr: {Error}",
                    audioBytes.Length, LogSanitizer.Clean(modelKey), LogSanitizer.Clean(stderr.Trim()));
                throw new InvalidOperationException($"Piper produced empty audio ({audioBytes.Length} bytes): {stderr.Trim()}");
            }

            return audioBytes;
        }
        finally
        {
            try { File.Delete(outputWavPath); } catch { /* best-effort cleanup */ }
        }
    }
}
