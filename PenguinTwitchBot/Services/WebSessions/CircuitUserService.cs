using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace PenguinTwitchBot.Services.WebSessions
{
    public class CircuitUserService(ILogger<CircuitUserService> logger, IIpLog ipLog) : ICircuitUserService
    {
        public ConcurrentDictionary<string, CircuitUser> Circuits { get; private set; } = new ConcurrentDictionary<string, CircuitUser>();

        public event EventHandler? CircuitsChanged;
        public event UserRemovedEventHandler? UserRemoved;

        void OnCircuitsChanged() => CircuitsChanged?.Invoke(this, EventArgs.Empty);
        void OnUserRemoved(string UserId)
        {
            var args = new UserRemovedEventArgs
            {
                UserId = UserId
            };
            UserRemoved?.Invoke(this, args);
        }

        public async Task Connect(string CircuitId, string UserName, string userId, string? userIp)
        {
            if (string.IsNullOrEmpty(CircuitId)) return;
            if (string.IsNullOrEmpty(UserName)) UserName = "Anonymous";
            if (string.IsNullOrEmpty(userIp)) userIp = "Unknown";
            if (Circuits.ContainsKey(CircuitId))
            {
                Circuits[CircuitId].UserName = UserName;
                Circuits[CircuitId].UserId = userId;
            }
            else
            {
                var circuitUser = new CircuitUser
                {
                    UserName = UserName,
                    UserId = userId,
                    CircuitId = CircuitId,
                    UserIp = userIp
                };
                Circuits[CircuitId] = circuitUser;
            }
            logger.LogInformation("{userId} connected to web interface. Ip: {ip}", UserName, userIp);
            OnCircuitsChanged();

            _ = Task.Run(async () =>
            {
                try
                {
                    await ipLog.LogInteractionAsync(UserName, userId, userIp);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error logging IP for {UserName} ({UserId})", UserName, userId);
                }
            });
        }

        public void Disconnect(string CircuitId)
        {
            Circuits.TryRemove(CircuitId, out var circuitRemoved);
            if (circuitRemoved != null)
            {
                OnUserRemoved(circuitRemoved.UserName);
                logger.LogInformation("{UserId} disconnected from web interface.", circuitRemoved.UserName);
                OnCircuitsChanged();
            }
        }

        public void UpdateUserLastSeen(string CircuitId, string uri)
        {
            if (string.IsNullOrEmpty(CircuitId)) return;
            if (Circuits.ContainsKey(CircuitId))
            {
                Circuits[CircuitId].LastPage = uri;
                Circuits[CircuitId].LastSeen = DateTime.UtcNow;
                var sanitizedUri = uri.Replace(Environment.NewLine, "").Replace("\n", "").Replace("\r", "");
                logger.LogInformation("{UserId} navigated to {Uri}.", Circuits[CircuitId].UserName, sanitizedUri);
                OnCircuitsChanged();
            }

        }


    }
}
