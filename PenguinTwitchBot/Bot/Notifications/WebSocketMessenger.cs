using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using PenguinTwitchBot.Application.DropGameNotifications;
using PenguinTwitchBot.Application.TTS;
using PenguinTwitchBot.Application.WheelSpinNotifications;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Extensions;

namespace PenguinTwitchBot.Bot.Notifications
{
    public class WebSocketMessenger : IWebSocketMessenger
    {
        private readonly Channel<QueuedMessage> _queue = Channel.CreateUnbounded<QueuedMessage>(new UnboundedChannelOptions
        {
            SingleReader = false,
            SingleWriter = false
        });
        private List<SocketConnection> websocketConnections = [];
        static readonly SemaphoreSlim _semaphoreSlim = new(1, 1);
        readonly ILogger<WebSocketMessenger> _logger;
        private bool Paused = false;
        private readonly Application.Notifications.IPenguinDispatcher _dispatcher;
        private readonly CancellationTokenSource _shutdownCts = new();
        private Task? _broadcastTask;
        private Task? _cleanupTask;
        private static readonly TimeSpan _idlePingInterval = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan _cleanupInterval = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan _shutdownTimeout = TimeSpan.FromSeconds(5);
        private static readonly JsonSerializerOptions _serializerOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private const int MaxDisplayNameLength = 64;
        private int _maxQueueSize = 1000;
        private int _perSocketQueueCapacity = 100;

        private sealed record QueuedMessage(string? Topic, string Payload);

        public WebSocketMessenger(ILogger<WebSocketMessenger> logger, Application.Notifications.IPenguinDispatcher dispatcher)
        {
            _logger = logger;
            SetupCleanUpTask();
            SetupBroadcastTask();
            _dispatcher = dispatcher;
        }

        public Task AddToQueue(string message) => Enqueue(null, message);

        public Task AddToQueue(string topic, string message) => Enqueue(topic, message);

        public Task<bool> TryAddToQueue(string topic, string message) => Enqueue(topic, message);

        public Task AddToQueue(WsEvent evt)
            => Enqueue(WsTopics.Events, JsonSerializer.Serialize(evt, _serializerOptions));

        public Task<bool> TryAddToQueue(WsEvent evt)
            => Enqueue(WsTopics.Events, JsonSerializer.Serialize(evt, _serializerOptions));

        private async Task<bool> Enqueue(string? topic, string message)
        {
            if (Paused) return false;
            await _semaphoreSlim.WaitAsync();
            try
            {
                if (websocketConnections.Count == 0)
                {
                    _logger.LogDebug("No websockets connected. Not adding message to queue.");
                    return false;
                }
                if (_queue.Reader.Count >= Volatile.Read(ref _maxQueueSize))
                {
                    _logger.LogWarning("Queue is full. Not adding message to queue.");
                    return false;
                }
                return _queue.Writer.TryWrite(new QueuedMessage(topic, message));
            }
            finally { _semaphoreSlim.Release(); }
        }

        public async Task Handle(Guid id, WebSocket webSocket, string? displayName = null, IEnumerable<string>? topics = null, bool multiplex = false)
        {
            _logger.LogInformation("Adding Websocket: {id}", id.ToString());
            var connection = new SocketConnection
            {
                Id = id,
                DisplayName = SanitizeDisplayName(displayName),
                WebSocket = webSocket,
                SenderCancellation = CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token),
                MultiplexEnvelope = multiplex
            };

            var initialTopics = WsTopics.Parse(topics);
            if (initialTopics.Count > 0)
                connection.SetSubscriptions(initialTopics);

            try
            {
                await _semaphoreSlim.WaitAsync();
                // Capacity read, channel creation and registration must be atomic so a settings
                // change cannot snapshot the connection list in between and leave a stale channel.
                connection.OutboundMessages = Channel.CreateBounded<string>(new BoundedChannelOptions(_perSocketQueueCapacity)
                {
                    FullMode = BoundedChannelFullMode.Wait,
                    SingleReader = true
                });
                websocketConnections.Add(connection);
            }
            finally { _semaphoreSlim.Release(); }

            connection.SendTask = Task.Run(() => SendMessagesAsync(connection, connection.SenderCancellation.Token));

            try
            {
                // Per-connection token so a forced disconnect ends the receive loop even when the peer never acks the close frame.
                await ReceiveMessage(connection, connection.SenderCancellation.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("Websocket operation cancelled during shutdown.");
            }
            catch (Exception)
            {
                _logger.LogDebug("Exception thrown in websocket messenger. This is expected when closing.");
            }
            await RemoveSocketsById([connection.Id]);
            if (connection.SendTask != null)
                await connection.SendTask;
            connection.SenderCancellation.Dispose();
            try
            {
                await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, CancellationToken.None);
            }
            catch (Exception)
            {
                _logger.LogDebug("Exception thrown in websocket messenger. This is expected when closing.");
            }
            _logger.LogInformation("Websocket closed: {id}", id.ToString());
        }

        /// <summary>Strips control characters and caps length so the client-supplied name is safe to log and display.</summary>
        public static string SanitizeDisplayName(string? displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return "Unknown";

            var trimmed = displayName.Trim();
            if (trimmed.Length > MaxDisplayNameLength)
                trimmed = trimmed[..MaxDisplayNameLength];

            var cleaned = string.Create(trimmed.Length, trimmed, (span, source) =>
            {
                for (var i = 0; i < source.Length; i++)
                    span[i] = char.IsControl(source[i]) ? '_' : source[i];
            });

            return string.IsNullOrWhiteSpace(cleaned) ? "Unknown" : cleaned;
        }

        public async Task<WebSocketMessengerStatus> GetStatusAsync()
        {
            try
            {
                await _semaphoreSlim.WaitAsync();
                return new WebSocketMessengerStatus(
                    _queue.Reader.Count,
                    Volatile.Read(ref _maxQueueSize),
                    Volatile.Read(ref _perSocketQueueCapacity),
                    websocketConnections.Select(connection =>
                    {
                        var telemetry = connection.GetTelemetry();
                        return new WebSocketClientStatus(
                            connection.Id,
                            connection.DisplayName,
                            connection.WebSocket.State,
                            telemetry.SentMessages,
                            telemetry.DroppedMessages,
                            telemetry.PeakPendingMessages,
                            connection.GetSubscriptions());
                    }).ToList());
            }
            finally { _semaphoreSlim.Release(); }
        }

        public async Task ApplySettingsAsync(int newMaxQueueSize, int newPerSocketQueueCapacity)
        {
            if (newMaxQueueSize is < 1 or > 100_000)
                throw new ArgumentOutOfRangeException(nameof(newMaxQueueSize), "Global queue capacity must be between 1 and 100,000.");
            if (newPerSocketQueueCapacity is < 1 or > 10_000)
                throw new ArgumentOutOfRangeException(nameof(newPerSocketQueueCapacity), "Per-socket queue capacity must be between 1 and 10,000.");

            try
            {
                await _semaphoreSlim.WaitAsync();
                _maxQueueSize = newMaxQueueSize;
                _perSocketQueueCapacity = newPerSocketQueueCapacity;
            }
            finally { _semaphoreSlim.Release(); }

            await ReconnectAllSocketsAsync();
        }

        public void ClearGlobalQueue()
        {
            while (_queue.Reader.TryRead(out _)) { }
        }

        public async Task<int> ReconnectAllSocketsAsync()
        {
            List<SocketConnection> connections;
            try
            {
                await _semaphoreSlim.WaitAsync();
                connections = websocketConnections.ToList();
            }
            finally { _semaphoreSlim.Release(); }

            foreach (var connection in connections)
            {
                try
                {
                    await connection.WebSocket.CloseOutputAsync(
                        WebSocketCloseStatus.EndpointUnavailable,
                        "Websocket settings changed",
                        CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Error requesting websocket reconnect for {id}", connection.Id);
                }
            }

            await RemoveSocketsById(connections.Select(connection => connection.Id).ToHashSet());
            return connections.Count;
        }

        public async Task<bool> ReconnectSocketAsync(Guid id)
        {
            SocketConnection? connection;
            try
            {
                await _semaphoreSlim.WaitAsync();
                connection = websocketConnections.FirstOrDefault(item => item.Id == id);
            }
            finally { _semaphoreSlim.Release(); }

            if (connection is null) return false;

            try
            {
                await connection.WebSocket.CloseOutputAsync(
                    WebSocketCloseStatus.EndpointUnavailable,
                    "Reconnect requested",
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error requesting websocket reconnect for {id}", id);
            }
            await RemoveSocketsById([id]);
            return true;
        }

        private void SetupBroadcastTask()
        {
            _broadcastTask = Task.Run(() => RunBroadcastLoopAsync(_shutdownCts.Token));
        }

        private async Task RunBroadcastLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                var lastNonPingSendUtc = DateTime.UtcNow;

                while (!cancellationToken.IsCancellationRequested)
                {
                    var sentMessage = false;

                    QueuedMessage? result = null;
                    if (_queue.Reader.TryRead(out var immediate))
                    {
                        result = immediate;
                    }
                    else
                    {
                        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        waitCts.CancelAfter(_idlePingInterval);
                        try
                        {
                            if (await _queue.Reader.WaitToReadAsync(waitCts.Token) && _queue.Reader.TryRead(out var awaited))
                            {
                                result = awaited;
                            }
                        }
                        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                        {
                            // Idle interval elapsed without a queued message; fall through to ping check.
                        }
                    }

                    if (result != null && !Paused)
                    {
                        await SendMessageToSockets(result, cancellationToken);
                        sentMessage = true;
                        lastNonPingSendUtc = DateTime.UtcNow;
                    }

                    var shouldPing = !sentMessage && DateTime.UtcNow - lastNonPingSendUtc >= _idlePingInterval;
                    if (!cancellationToken.IsCancellationRequested && shouldPing)
                    {
                        await SendMessageToSockets(new QueuedMessage(null, "ping"), cancellationToken);
                        lastNonPingSendUtc = DateTime.UtcNow;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("BroadcastTask cancelled for shutdown.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BroadcastTask failed unexpectedly.");
            }
        }


        private async Task ReceiveMessage(SocketConnection connection, CancellationToken cancellationToken)
        {
            var webSocket = connection.WebSocket;
            while (webSocket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                var data = await ReadStringAsync(webSocket, cancellationToken);
                if (data == null) continue;
                if (data.Length > 0 && data.Equals("pong"))
                {
                    continue;
                }
                else if (data.Length > 0 && data.StartsWith("{\"type\":\"pong\""))
                {
                    try
                    {
                        var pong = JsonSerializer.Deserialize<DropGamePongMessage>(data, _serializerOptions);
                        if (pong != null && !string.IsNullOrWhiteSpace(pong.Game))
                        {
                            await _dispatcher.Publish(new DropGameHeartbeatNotification(
                                pong.Game,
                                pong.ActiveTokens,
                                pong.CompletingTokens,
                                pong.OverlayKey));
                        }
                    }
                    catch (JsonException)
                    {
                        // Malformed pong JSON should not disconnect the socket
                    }
                    continue;
                } else if (data.Length >0 && data.StartsWith("TTSComplete: "))
                {
                    await _dispatcher.Publish(new TTSDeleteNotification(data));
                } else if(data.Length > 0 && data.StartsWith("{\"wheel\":"))
                {
                    var wheelSpinComplete = JsonSerializer.Deserialize<WheelSpinComplete>(data);
                    if (wheelSpinComplete != null)
                        await _dispatcher.Publish(new WheelSpinCompleteNotification(wheelSpinComplete));
                } else if (data.Length > 0 && data.StartsWith("{\"dropToken\":"))
                {
                    try
                    {
                        var dropComplete = JsonSerializer.Deserialize<DropGameCompleteMessage>(data, _serializerOptions);
                        if (dropComplete != null && !string.IsNullOrWhiteSpace(dropComplete.DropToken))
                            await _dispatcher.Publish(new DropGameCompleteNotification(
                                dropComplete.DropToken,
                                dropComplete.LandingX,
                                dropComplete.WinningBucketIndex,
                                dropComplete.OverlayKey,
                                dropComplete.ParachuteDestroyed,
                                dropComplete.Score,
                                dropComplete.IsBullseye,
                                dropComplete.IsWin,
                                dropComplete.IsHit,
                                dropComplete.BalloonPopped,
                                dropComplete.StrokeNumber,
                                dropComplete.BaseScore,
                                dropComplete.StrokePenalty,
                                dropComplete.StartAxisPosition,
                                dropComplete.IsLipOut,
                                dropComplete.GreenRadiusRatio,
                                dropComplete.RacePlacement,
                                dropComplete.LapTimeSeconds,
                                dropComplete.WreckCount,
                                dropComplete.RacingMode,
                                dropComplete.LapsCompleted,
                                dropComplete.KnockoutCount,
                                dropComplete.KillerDropToken,
                                dropComplete.IsTotaled));
                    }
                    catch (JsonException)
                    {
                        // Malformed completion JSON should not disconnect the socket
                    }
                } else if (data.Length > 0 && data.StartsWith('{'))
                {
                    HandleSubscriptionRequest(connection, data);
                }
            }
        }

        private void HandleSubscriptionRequest(SocketConnection connection, string data)
        {
            WsSubscriptionRequest? request;
            try
            {
                request = JsonSerializer.Deserialize<WsSubscriptionRequest>(data, _serializerOptions);
            }
            catch (JsonException)
            {
                return;
            }

            if (request?.Request is null) return;
            if (!request.Request.Equals("subscribe", StringComparison.OrdinalIgnoreCase)) return;

            var topics = WsTopics.Parse(request.Topics);
            connection.SetSubscriptions(topics);
            if (request.Multiplex.HasValue)
                connection.MultiplexEnvelope = request.Multiplex.Value;
            _logger.LogInformation("Websocket {id} ({name}) subscribed to [{topics}] (multiplex: {multiplex})", connection.Id, connection.DisplayName, string.Join(", ", topics), connection.MultiplexEnvelope);
        }

        private static async Task<string?> ReadStringAsync(WebSocket ws, CancellationToken ct = default)
        {
            var buffer = new ArraySegment<byte>(new byte[1024 * 8]);

            using MemoryStream ms = new();
            WebSocketReceiveResult receiveResult;

            do
            {
                ct.ThrowIfCancellationRequested();

                receiveResult = await ws.ReceiveAsync(buffer, ct);
                if (buffer.Array == null) return null;
                ms.Write(buffer.Array, buffer.Offset, receiveResult.Count);

            } while (!receiveResult.EndOfMessage);


            ms.Seek(0, SeekOrigin.Begin); // Changing stream position to cover whole message


            if (receiveResult.MessageType != WebSocketMessageType.Text)
                return null;

            using StreamReader reader = new(ms, System.Text.Encoding.UTF8);
            return await reader.ReadToEndAsync(ct); // decoding message
        }

        public async Task CloseAllSockets()
        {
            _logger.LogDebug("Closing all sockets");

            // Signal shutdown to all operations
            _shutdownCts.Cancel();

            var sockets = await GetSocketSnapshot(_shutdownCts.Token,x => x.WebSocket.State == WebSocketState.Open || x.WebSocket.State == WebSocketState.Connecting);

            var closeTasks = sockets.Select(async socket =>
            {
                try
                {
                    await socket.WebSocket.CloseOutputAsync(WebSocketCloseStatus.EndpointUnavailable, String.Empty, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Error closing socket {id}", socket.Id);
                }
            });

            await Task.WhenAll(closeTasks);

            try
            {
                if (_broadcastTask != null)
                    await _broadcastTask.WaitAsync(_shutdownTimeout);
                if (_cleanupTask != null)
                    await _cleanupTask.WaitAsync(_shutdownTimeout);
            }
            catch (TimeoutException)
            {
                _logger.LogWarning("Background tasks did not complete within timeout during shutdown.");
            }

            _logger.LogDebug("Closed all sockets");
        }

        private async Task SendMessageToSockets(QueuedMessage message, CancellationToken cancellationToken)
        {
            var toSentTo = await GetSocketSnapshot(cancellationToken);

            foreach (var websocketConnection in toSentTo)
            {
                if (websocketConnection.WebSocket.State != WebSocketState.Open) continue;
                if (!websocketConnection.IsSubscribedTo(message.Topic)) continue;

                websocketConnection.MessageQueued();
                string payloadToSend;
                if (websocketConnection.MultiplexEnvelope && message.Topic != null)
                {
                    payloadToSend = JsonSerializer.Serialize(new
                    {
                        topic = message.Topic,
                        payload = message.Payload
                    });
                }
                else
                {
                    payloadToSend = message.Payload;
                }

                if (!websocketConnection.OutboundMessages.Writer.TryWrite(payloadToSend))
                {
                    websocketConnection.MessageDropped();
                    _logger.LogWarning("Outbound websocket queue is full for {id}; dropping message.", websocketConnection.Id);
                }
            }
        }

        private async Task SendMessagesAsync(SocketConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                await foreach (var message in connection.OutboundMessages.Reader.ReadAllAsync(cancellationToken))
                {
                    connection.MessageDequeued();
                    var bytes = Encoding.UTF8.GetBytes(message);
                    await connection.WebSocket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
                    connection.MessageSent();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug("Websocket sender cancelled for {id}.", connection.Id);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error sending websocket message to {id}", connection.Id);
                await RemoveSocketsById([connection.Id]);
            }
        }

        private void SetupCleanUpTask()
        {
            _cleanupTask = Task.Run(() => RunCleanupLoopAsync(_shutdownCts.Token));
        }

        private async Task RunCleanupLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var closedSockets = await PruneClosedSockets(cancellationToken);

                    foreach (var closedWebsocketConnection in closedSockets)
                    {
                        closedWebsocketConnection.SenderCancellation.Cancel();
                        closedWebsocketConnection.OutboundMessages.Writer.TryComplete();
                        _logger.LogInformation("Closing Socket: {id}", closedWebsocketConnection.Id);
                    }

                    if (closedSockets.Count > 0 && !await HasOpenSockets(cancellationToken))
                        ClearGlobalQueue();

                    try
                    {
                        await Task.Delay(_cleanupInterval, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("CleanupTask cancelled for shutdown.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CleanupTask failed unexpectedly.");
            }
            finally
            {
                _logger.LogDebug("CleanupTask exiting.");
            }
        }

        private async Task<List<SocketConnection>> GetSocketSnapshot(CancellationToken cancellationToken, Func<SocketConnection, bool>? predicate = null)
        {
            try
            {
                await _semaphoreSlim.WaitAsync();
                var query = predicate == null ? websocketConnections : websocketConnections.Where(predicate);
                return query.ToList();
            }
            finally { _semaphoreSlim.Release(); }
        }

        private async Task<bool> HasOpenSockets(CancellationToken cancellationToken)
            => (await GetSocketSnapshot(cancellationToken, x => x.WebSocket.State == WebSocketState.Open || x.WebSocket.State == WebSocketState.Connecting)).Count > 0;

        private async Task RemoveSocketsById(HashSet<Guid> socketIds)
        {
            List<SocketConnection> removedSockets;
            bool noConnections;
            try
            {
                await _semaphoreSlim.WaitAsync();
                removedSockets = websocketConnections.Where(x => socketIds.Contains(x.Id)).ToList();
                websocketConnections = websocketConnections.Where(x => !socketIds.Contains(x.Id)).ToList();
                noConnections = websocketConnections.Count == 0;

                foreach (var socket in removedSockets)
                {
                    socket.SenderCancellation.Cancel();
                    socket.OutboundMessages.Writer.TryComplete();
                }
            }
            finally { _semaphoreSlim.Release(); }

            if (noConnections)
                ClearGlobalQueue();

        }

        private async Task<List<SocketConnection>> PruneClosedSockets(CancellationToken cancellationToken)
        {
            var acquiredSemaphore = false;
            try
            {
                await _semaphoreSlim.WaitAsync(cancellationToken);
                acquiredSemaphore = true;

                var openSockets = websocketConnections.Where(x => x.WebSocket.State == WebSocketState.Open || x.WebSocket.State == WebSocketState.Connecting).ToList();
                var closedSockets = websocketConnections.Where(x => x.WebSocket.State != WebSocketState.Open && x.WebSocket.State != WebSocketState.Connecting).ToList();

                foreach (var socket in closedSockets)
                {
                    socket.SenderCancellation.Cancel();
                    socket.OutboundMessages.Writer.TryComplete();
                }

                websocketConnections = openSockets;
                return closedSockets;
            }
            finally
            {
                if (acquiredSemaphore)
                    _semaphoreSlim.Release();
            }
        }

        public void Pause()
        {
            Paused = true;
            ClearGlobalQueue();
        }

        public void Resume()
        {
            Paused = false;
        }

        public bool IsPaused { get { return Paused; } }
    }

    public class SocketConnection
    {
        public Guid Id { get; set; }
        public string DisplayName { get; set; } = "Unknown";
        public bool MultiplexEnvelope { get; set; }
        private int _pendingMessages;
        private int _sentMessages;
        private int _droppedMessages;
        private int _peakPendingMessages;
        private HashSet<string>? _subscriptions;
        public WebSocket WebSocket { get; set; } = null!;
        public Channel<string> OutboundMessages { get; set; } = null!;
        public Task? SendTask { get; set; }
        public CancellationTokenSource SenderCancellation { get; set; } = null!;

        public void SetSubscriptions(HashSet<string> topics) => Volatile.Write(ref _subscriptions, topics);

        public IReadOnlyList<string> GetSubscriptions()
            => Volatile.Read(ref _subscriptions)?.OrderBy(topic => topic).ToList() ?? [];

        // Untopiced messages (ping/broadcast) and clients that never subscribed receive everything.
        public bool IsSubscribedTo(string? topic)
        {
            if (topic == null) return true;
            var subscriptions = Volatile.Read(ref _subscriptions);
            return subscriptions == null || subscriptions.Contains(topic);
        }

        public void MessageQueued()
        {
            var pendingMessages = Interlocked.Increment(ref _pendingMessages);
            UpdatePeak(ref _peakPendingMessages, pendingMessages);
        }

        public void MessageDequeued() => Interlocked.Decrement(ref _pendingMessages);

        public void MessageSent() => Interlocked.Increment(ref _sentMessages);

        public void MessageDropped()
        {
            Interlocked.Decrement(ref _pendingMessages);
            Interlocked.Increment(ref _droppedMessages);
        }

        public (int SentMessages, int DroppedMessages, int PeakPendingMessages) GetTelemetry()
            => (Volatile.Read(ref _sentMessages), Volatile.Read(ref _droppedMessages), Volatile.Read(ref _peakPendingMessages));

        private static void UpdatePeak(ref int peak, int value)
        {
            int current;
            do
            {
                current = Volatile.Read(ref peak);
                if (value <= current) return;
            }
            while (Interlocked.CompareExchange(ref peak, value, current) != current);
        }
    }
}