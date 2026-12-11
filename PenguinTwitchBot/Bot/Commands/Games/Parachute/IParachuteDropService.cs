using PenguinTwitchBot.Bot.Events.Chat;

namespace PenguinTwitchBot.Bot.Commands.Games.Parachute
{
    public interface IParachuteDropService
    {
        Task<string> TriggerParachuteDropAsync(
            CommandEventArgs eventArgs,
            string? emoteOrImage = null,
            string? themeOverrideId = null,
            double? forcedStartX = null,
            double? forcedWindAccelX = null,
            bool skipMinimumDurationCheck = false,
            bool allowDirectUrlOrPath = true,
            double? forcedInitialVx = null,
            double? forcedTargetCenterX = null);

        Task<List<DropletInstanceDto>> SpawnDropletsAsync(DropletSpawnRequest request);

        Task<List<RocketInstanceDto>> FireRocketsAsync(RocketFireRequest request);

        Task<DropGameSessionDto> StartSessionAsync(
            int? durationSeconds = null,
            string? themeOverrideId = null,
            string? triggeredBy = null);

        Task<DropGameSessionDto?> StopSessionAsync(string? triggeredBy = null);

        DropGameSessionDto? GetCurrentSession();
        Task<(int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason)> GetUserSessionEntryStatusAsync(string userId, string username)
            => Task.FromResult<(int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason)>((0, 0, true, null));
        int GetQueuedSessionCount();
        Task ClearSessionQueueAsync();
        Task ProcessCompletionAsync(PendingDropRecord record);
    }
}

