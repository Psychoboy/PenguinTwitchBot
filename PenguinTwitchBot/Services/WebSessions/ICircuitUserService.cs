using System.Collections.Concurrent;

namespace PenguinTwitchBot.Services.WebSessions
{
    public interface ICircuitUserService
    {
        ConcurrentDictionary<string, CircuitUser> Circuits { get; }

        event EventHandler CircuitsChanged;
        event UserRemovedEventHandler UserRemoved;

        Task Connect(string CircuitId, string UserName, string userId, string? userIp);
        void Disconnect(string CircuitId);

        void UpdateUserLastSeen(string CircuitId, string uri);
    }
}
