using System.Security.Cryptography;

namespace PenguinTwitchBot.Services;

public interface ISpaBuildVersionProvider
{
    string GetBuildId();
}

public sealed class SpaBuildVersionProvider(IWebHostEnvironment environment) : ISpaBuildVersionProvider
{
    private readonly Lock _lock = new();
    private DateTime _cachedWriteTimeUtc;
    private string _cachedBuildId = string.Empty;

    public string GetBuildId()
    {
        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var indexPath = Path.Combine(webRoot, "app", "index.html");

        try
        {
            var writeTime = File.GetLastWriteTimeUtc(indexPath);
            if (!File.Exists(indexPath)) return string.Empty;

            lock (_lock)
            {
                if (writeTime == _cachedWriteTimeUtc && _cachedBuildId.Length > 0) return _cachedBuildId;

                var hash = SHA256.HashData(File.ReadAllBytes(indexPath));
                _cachedBuildId = Convert.ToHexString(hash)[..16].ToLowerInvariant();
                _cachedWriteTimeUtc = writeTime;
                return _cachedBuildId;
            }
        }
        catch (IOException)
        {
            return _cachedBuildId;
        }
        catch (UnauthorizedAccessException)
        {
            return _cachedBuildId;
        }
    }
}
