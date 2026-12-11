namespace PenguinTwitchBot.Services.WebSessions;

public interface IIpLog
{
    Task<bool> AddLogEntry(string username, string userId, string ipAddress);
    Task LogInteractionAsync(string username, string userId, string ipAddress, TimeSpan? cacheDuration = null);
    bool IsInteractionCached(string userId, string ipAddress);
    Task CleanupOldIpLogs();
}

