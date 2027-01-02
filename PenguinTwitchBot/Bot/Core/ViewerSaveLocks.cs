using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Bot.Core
{
    /// <summary>Per-UserId locks for saves that can rename a viewer, so each rename is recorded once.</summary>
    internal static class ViewerSaveLocks
    {
        private static readonly KeyedSemaphore Locks = new();

        public static Task<IDisposable> AcquireAsync(string userId, CancellationToken cancellationToken = default) =>
            Locks.AcquireAsync(userId, cancellationToken);
    }
}
