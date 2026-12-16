using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PenguinTwitchBot.Bot.TwitchServices
{
    public class SettingsFileManager : ISettingsFileManager
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<SettingsFileManager> _logger;
        static readonly SemaphoreSlim _semaphoreSlim = new(1, 1);
        private const int MaxBackups = 3;
        private const int MaxIoRetries = 5;
        private const int InitialRetryDelayMs = 50;

        public SettingsFileManager(ILogger<SettingsFileManager> logger, IConfiguration configuration)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task AddOrUpdateAppSetting<T>(string sectionPathKey, T value)
        {
            var filePath = _configuration["Secrets:SecretsConf"] ?? throw new Exception("Invalid file configuration");
            await AddOrUpdateSettingsInFile([new KeyValuePair<string, object?>(sectionPathKey, value)], filePath, $"updating setting '{sectionPathKey}'");
        }

        public async Task AddOrUpdateAppSettings(IEnumerable<KeyValuePair<string, object?>> settings)
        {
            var filePath = _configuration["Secrets:SecretsConf"] ?? throw new Exception("Invalid file configuration");
            await AddOrUpdateSettingsInFile(settings, filePath, "updating batch settings");
        }

        public async Task CreateAppSettings(IEnumerable<KeyValuePair<string, object?>> settings)
        {
            var filePath = Path.GetFullPath(_configuration["Secrets:SecretsConf"] ?? throw new Exception("Invalid file configuration"));
            var jsonObj = new JObject();
            foreach (var kvp in settings)
            {
                SetValueRecursively(kvp.Key, jsonObj, kvp.Value);
            }

            await _semaphoreSlim.WaitAsync();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                var tempFilePath = filePath + ".tmp";
                await File.WriteAllTextAsync(tempFilePath, jsonObj.ToString(Formatting.Indented));
                File.Move(tempFilePath, filePath);
            }
            finally
            {
                _semaphoreSlim.Release();
            }
        }

        public async Task AddOrUpdateMainAppSetting<T>(string sectionPathKey, T value)
        {
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
            await AddOrUpdateSettingsInFile([new KeyValuePair<string, object?>(sectionPathKey, value)], filePath, $"updating main setting '{sectionPathKey}'");
        }

        private async Task AddOrUpdateSettingsInFile(IEnumerable<KeyValuePair<string, object?>> settings, string filePath, string operationDescription)
        {
            var lockTaken = false;
            try
            {
                await _semaphoreSlim.WaitAsync();
                lockTaken = true;

                await ExecuteWithRetryAsync(async () =>
                {
                    string json = await File.ReadAllTextAsync(filePath);
                    var jsonObj = JsonConvert.DeserializeObject<JObject>(json) ?? throw new InvalidOperationException();

                    foreach (var kvp in settings)
                    {
                        SetValueRecursively(kvp.Key, jsonObj, kvp.Value);
                    }

                    string output = Newtonsoft.Json.JsonConvert.SerializeObject(jsonObj, Newtonsoft.Json.Formatting.Indented);
                    await WriteSettingsFileAtomically(filePath, output);
                }, operationDescription, filePath);

                // Don't wait for the file watcher; apply the change immediately.
                (_configuration as IConfigurationRoot)?.Reload();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating settings");
                throw;
            }
            finally
            {
                if (lockTaken)
                {
                    _semaphoreSlim.Release();
                }
            }
        }

        private async Task ExecuteWithRetryAsync(Func<Task> operation, string operationName, string filePath)
        {
            for (var attempt = 1; attempt <= MaxIoRetries; attempt++)
            {
                try
                {
                    await operation();
                    return;
                }
                catch (Exception ex) when (IsTransientFileException(ex) && attempt < MaxIoRetries)
                {
                    var delayMs = InitialRetryDelayMs * (1 << (attempt - 1));
                    _logger.LogWarning(ex,
                        "Transient file IO issue while {OperationName} on {FilePath}. Retrying {Attempt}/{MaxAttempts} in {DelayMs}ms.",
                        operationName,
                        filePath,
                        attempt,
                        MaxIoRetries,
                        delayMs);
                    await Task.Delay(delayMs);
                }
            }

            // Final attempt lets the original exception propagate with its full stack trace.
            await operation();
        }

        private static bool IsTransientFileException(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException;
        }

        private async Task WriteSettingsFileAtomically(string filePath, string content)
        {
            string? tempFilePath = null;
            bool enteredReplacementPhase = false;
            try
            {
                await RotateBackups(filePath);

                tempFilePath = filePath + ".tmp";
                await File.WriteAllTextAsync(tempFilePath, content);

                if (!File.Exists(filePath))
                {
                    enteredReplacementPhase = true;
                    File.Move(tempFilePath, filePath);
                    tempFilePath = null;
                    return;
                }

                var original = new FileInfo(filePath);
                var replacement = new FileInfo(tempFilePath);

                original.IsReadOnly = false;
                replacement.IsReadOnly = false;

                enteredReplacementPhase = true;
                File.Replace(tempFilePath, filePath, null, true);
                tempFilePath = null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error writing settings file atomically.");

                if (!string.IsNullOrEmpty(tempFilePath) && File.Exists(tempFilePath))
                {
                    try { File.Delete(tempFilePath); }
                    catch
                    {
                        // ignore any exceptions during cleanup
                    }
                }

                if (enteredReplacementPhase)
                {
                    _logger.LogError("Replacement phase failed. Attempting to restore from backup.");
                    await RestoreFromBackup(filePath);
                }

                throw;
            }
        }

        private static async Task RotateBackups(string filePath)
        {
            string oldestBackup = GetBackupPath(filePath, MaxBackups);
            if (File.Exists(oldestBackup))
            {
                File.Delete(oldestBackup);
            }

            for (int i = MaxBackups - 1; i >= 1; i--)
            {
                string src = GetBackupPath(filePath, i);
                string dst = GetBackupPath(filePath, i + 1);
                if (File.Exists(src))
                {
                    File.Move(src, dst);
                }
            }

            if (File.Exists(filePath))
            {
                string firstBackup = GetBackupPath(filePath, 1);
                File.Copy(filePath, firstBackup, overwrite: true);
                await Task.CompletedTask;
            }
        }

        private async Task RestoreFromBackup(string filePath)
        {
            for (int i = 1; i <= MaxBackups; i++)
            {
                string backupPath = GetBackupPath(filePath, i);
                if (File.Exists(backupPath))
                {
                    try
                    {
                        File.Copy(backupPath, filePath, overwrite: true);
                        _logger.LogInformation("Successfully restored settings file from backup: {BackupPath}", backupPath);
                        return;
                    }
                    catch (Exception restoreEx)
                    {
                        _logger.LogError(restoreEx, "Failed to restore from backup: {BackupPath}", backupPath);
                    }
                }
            }

            _logger.LogCritical("All backups failed to restore. Settings file may be corrupted at: {FilePath}", filePath);
            await Task.CompletedTask;
        }

        private static string GetBackupPath(string filePath, int backupIndex)
        {
            return $"{filePath}.bak.{backupIndex}";
        }

        private static void SetValueRecursively<T>(string sectionPathKey, JObject jsonObj, T value)
        {
            var sections = sectionPathKey.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (sections.Length == 0)
            {
                throw new ArgumentException("Invalid section path key", nameof(sectionPathKey));
            }

            var currentObject = jsonObj;
            for (var i = 0; i < sections.Length - 1; i++)
            {
                var section = sections[i];
                if (currentObject[section] is not JObject childObject)
                {
                    childObject = new JObject();
                    currentObject[section] = childObject;
                }

                currentObject = childObject;
            }

            var finalSection = sections[^1];
            currentObject[finalSection] = value is null ? JValue.CreateNull() : JToken.FromObject(value);
        }
    }
}