using System.Globalization;
using System.Text.Json;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Services.Chat;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Bot.Commands.Games.Platform
{
    public interface IPlatformRouletteService
    {
        Task<DropGameSessionDto> StartSessionAsync(int? durationSeconds = null, string? themeOverrideId = null, string? triggeredBy = null);
        Task OpenRoundIfIdleAsync(string? triggeredBy = null);
        Task CloseJoiningAsync();
        Task<DropGameSessionDto?> StopSessionAsync(string? triggeredBy = null);
        Task<bool> JoinAsync(CommandEventArgs eventArgs, string? input, bool allowDirectUrlOrPath = true);
        DropGameSessionDto? GetCurrentSession();
        Task<int> GetPadChoiceCountAsync();
        Task<(int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason)> GetUserSessionEntryStatusAsync(string userId, string username);
        int GetQueuedSessionCount();
        Task ClearSessionQueueAsync();
        Task<object> GetOverlayStateAsync();
    }

    public sealed record PlatformPlayer(int Id, CommandEventArgs EventArgs, int Pad, string EmoteUrl, string Color)
    {
        public string UserId => EventArgs.UserId;
        public string DisplayName => EventArgs.DisplayName;
    }

    public sealed record PlatformPlayerResult(PlatformPlayer Player, int PadsOutlasted, bool Won, int Score);

    public class PlatformRouletteService(
        IServiceBackbone serviceBackbone,
        ICommandHandler commandHandler,
        IDefaultCommandTriggerService defaultCommandTriggerService,
        IEmoteService emoteService,
        IWebSocketMessenger webSocketMessenger,
        Application.Notifications.IPenguinDispatcher dispatcher,
        IDropGamesSettingsService settingsService,
        IDropRegistry dropRegistry,
        ILogger<PlatformRouletteService> logger,
        IChatColorService? chatColorService = null,
        MediaUploadService? mediaUploadService = null,
        IGamePacingService? gamePacingService = null,
        ILiveGamesNotifier? liveGamesNotifier = null,
        Records.IGameScoreService? gameScoreService = null,
        Overlay.Credits.ICreditsEventCollector? creditsCollector = null)
        : BaseCommandService(serviceBackbone, commandHandler, ModuleNameValue, dispatcher), IHostedService, IPlatformRouletteService, IDisposable
    {
        public const string ModuleNameValue = "PlatformRoulette";
        public const string CommandName = "platform";
        public const string GameName = "platform";

        // Scoring: the falls are over and the result is locked in, so a stop no longer cancels the outcome triggers.
        private enum Phase { Idle, Joining, Falling, Scoring }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        private readonly IChatColorService _chatColorService = chatColorService ?? new ChatColorService();
        private readonly DropGameSessionManager _sessionManager = new(logger);
        private readonly Lock _roundLock = new();
        private readonly List<PlatformPlayer> _players = [];

        private Phase _phase = Phase.Idle;
        private string _roundId = string.Empty;
        private string? _endingRoundId;
        private string? _themeOverrideId;
        private string _triggeredBy = "System";
        private int _durationSeconds;
        private int _padCount;
        private int _nextPlayerId;
        private PlatformRoundPlan? _plan;
        private DateTime _fallsStartedUtc;
        private List<PlatformPlayerResult>? _lastResults;
        private CancellationTokenSource? _roundCts;

        internal Random Random { get; set; } = Random.Shared;
        internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = Task.Delay;
        internal TimeSpan QueuedRoundDelay { get; set; } = TimeSpan.FromSeconds(7);
        internal Task RoundTask { get; private set; } = Task.CompletedTask;

        public override async Task Register()
        {
            await RegisterDefaultCommand(CommandName, this, ModuleName, Rank.Viewer, userCooldown: 5);
        }

        public Task StartAsync(CancellationToken cancellationToken) => Register();

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _sessionManager.RemoveQueuedSessions();
            _sessionManager.ExchangeStopSession();
            lock (_roundLock)
            {
                _roundCts?.Cancel();
                _phase = Phase.Idle;
                _plan = null;
            }
            dropRegistry.SetSessionActive(DropGameType.Platform, false);
            return Task.CompletedTask;
        }

        public DropGameSessionDto? GetCurrentSession() => _sessionManager.GetCurrentSessionDto(GameName);

        public async Task<int> GetPadChoiceCountAsync()
        {
            if (!(await settingsService.GetSettingsAsync()).Platform.AllowPadChoice) return 0;
            lock (_roundLock) return _phase == Phase.Joining ? _padCount : 0;
        }

        public async Task<(int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason)> GetUserSessionEntryStatusAsync(string userId, string username)
        {
            var settings = (await settingsService.GetSettingsAsync()).Platform;
            lock (_roundLock)
            {
                var joined = _players.Any(p => p.UserId == userId) ? 1 : 0;
                if (_phase != Phase.Joining) return (joined, 1, false, DropGameEntryBlock.Closing);
                if (joined == 1) return (1, 1, false, DropGameEntryBlock.EntryLimit);
                if (_players.Count >= settings.MaxPlayers) return (0, 1, false, DropGameEntryBlock.Closing);
                return (0, 1, true, null);
            }
        }

        public int GetQueuedSessionCount() => _sessionManager.QueuedCount;

        public Task ClearSessionQueueAsync()
        {
            _sessionManager.RemoveQueuedSessions();
            return Task.CompletedTask;
        }

        public Task<DropGameSessionDto> StartSessionAsync(int? durationSeconds = null, string? themeOverrideId = null, string? triggeredBy = null) =>
            OpenRoundAsync(durationSeconds, themeOverrideId, triggeredBy, queueIfBusy: true);

        public Task OpenRoundIfIdleAsync(string? triggeredBy = null) => OpenRoundAsync(null, null, triggeredBy, queueIfBusy: false);

        private async Task<DropGameSessionDto> OpenRoundAsync(int? durationSeconds, string? themeOverrideId, string? triggeredBy, bool queueIfBusy)
        {
            var all = await settingsService.GetSettingsAsync();
            var settings = all.Platform;
            if (!settings.GameEnabled)
                throw new InvalidOperationException("Platforms Roulette is disabled. Enable it in the game settings first.");

            var duration = Math.Clamp(durationSeconds ?? settings.DefaultSessionDurationSeconds, 10, 600);
            await _sessionManager.SessionLock.WaitAsync();
            try
            {
                lock (_roundLock)
                {
                    if (_phase != Phase.Idle && !queueIfBusy)
                    {
                        return GetCurrentSession() ?? new DropGameSessionDto { GameType = GameName, IsActive = true };
                    }
                    if (_phase != Phase.Idle)
                    {
                        _sessionManager.EnqueueSession(durationSeconds, themeOverrideId, triggeredBy);
                        return new DropGameSessionDto
                        {
                            GameType = GameName,
                            IsQueued = true,
                            QueuePosition = _sessionManager.QueuedCount,
                            TotalDurationSeconds = duration,
                            RemainingSeconds = duration
                        };
                    }

                    _phase = Phase.Joining;
                    _roundId = Guid.NewGuid().ToString("N");
                    _themeOverrideId = themeOverrideId;
                    _triggeredBy = triggeredBy ?? "System";
                    _durationSeconds = duration;
                    _padCount = settings.PadCount;
                    _nextPlayerId = 0;
                    _players.Clear();
                    _plan = null;
                    _lastResults = null;
                    _roundCts?.Dispose();
                    _roundCts = new CancellationTokenSource();
                }

                var roundId = _roundId;
                _sessionManager.CreateAndSetActiveSession(duration, themeOverrideId, triggeredBy ?? "System", async _ =>
                {
                    await CloseJoiningAsync(roundId);
                });
                dropRegistry.SetSessionActive(DropGameType.Platform, true);
            }
            finally
            {
                _sessionManager.SessionLock.Release();
            }

            await BroadcastAsync("open");
            await DropGameBroadcastCoordinator.BroadcastOtherGameStatusAsync(webSocketMessenger, logger, WsTopics.Platform, GameName, isOtherGameActive: true,
                activeGames: DropGameBroadcastCoordinator.GetActiveGameNames(dropRegistry));

            if (settings.AnnounceSessionStatusInChat && !string.IsNullOrWhiteSpace(settings.SessionStartChatMessageTemplate))
            {
                await ServiceBackbone.SendChatMessage(settings.SessionStartChatMessageTemplate
                    .Replace("{duration}", duration.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
                    .Replace("{pads}", _padCount.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase));
            }

            var startVars = await RoundVariablesAsync(all);
            await FireTriggerAsync(DefaultCommandEventTypes.PlatformStart, SystemEventArgs(_triggeredBy), startVars);

            return GetCurrentSession() ?? new DropGameSessionDto { GameType = GameName, IsActive = true, TotalDurationSeconds = duration, RemainingSeconds = duration };
        }

        public async Task<bool> JoinAsync(CommandEventArgs eventArgs, string? input, bool allowDirectUrlOrPath = true)
        {
            ArgumentNullException.ThrowIfNull(eventArgs);
            if (string.IsNullOrWhiteSpace(eventArgs.UserId)) return false;

            var all = await settingsService.GetSettingsAsync();
            var settings = all.Platform;
            Phase phase;
            lock (_roundLock) phase = _phase;

            if (phase == Phase.Idle)
            {
                if (!settings.GameEnabled) return false;
                if (!settings.AutoStartOnCommand)
                {
                    await ServiceBackbone.SendChatMessage($"@{eventArgs.DisplayName}, there's no Platforms Roulette round open right now.");
                    return false;
                }
                await OpenRoundIfIdleAsync(eventArgs.DisplayName);
            }

            string roundId;
            int padCount;
            lock (_roundLock)
            {
                if (_phase != Phase.Joining) return false;
                roundId = _roundId;
                padCount = _padCount;
            }

            var (pickedPad, emoteInput) = ParseInput(input, settings.AllowPadChoice, padCount);
            var theme = await DropGameMediaResolver.ResolveAndPrepareThemeAsync(all, _themeOverrideId, settings.ActiveThemeId, emoteService, dropRegistry);
            var emoteUrl = await DropGameMediaResolver.ResolveCharacterOrEmoteUrlAsync(
                emoteService, eventArgs, emoteInput, theme.DefaultCharacterImageUrl, allowDirectUrlOrPath, fallbackToEventArgsArg: false) ?? string.Empty;
            dropRegistry.RegisterAllowedProxyUrl(emoteUrl);
            var color = !string.IsNullOrWhiteSpace(eventArgs.Color) && eventArgs.Color.StartsWith('#')
                ? eventArgs.Color
                : _chatColorService.GetOrAssignColor(eventArgs.UserId, eventArgs.Color);

            PlatformPlayer player;
            lock (_roundLock)
            {
                if (_phase != Phase.Joining || _roundId != roundId || _players.Count >= settings.MaxPlayers || _players.Any(p => p.UserId == eventArgs.UserId))
                    return false;

                var pad = pickedPad ?? PlatformRoundPlanner.PickPad(PlayersPerPad(), Random);
                player = new PlatformPlayer(++_nextPlayerId, eventArgs, pad, emoteUrl, color);
                _players.Add(player);
            }

            _sessionManager.RecordUserDrop(eventArgs.UserId);

            await BroadcastAsync("join", player.Id);
            return true;
        }

        public Task CloseJoiningAsync() => CloseJoiningAsync(null);

        private async Task CloseJoiningAsync(string? expectedRoundId)
        {
            lock (_roundLock)
            {
                if (_phase != Phase.Joining || (expectedRoundId != null && _roundId != expectedRoundId)) return;
            }

            await _sessionManager.SessionLock.WaitAsync();
            try
            {
                _sessionManager.ExchangeStopSession();
            }
            finally
            {
                _sessionManager.SessionLock.Release();
            }

            var settings = (await settingsService.GetSettingsAsync()).Platform;
            var token = CancellationToken.None;
            PlatformRoundPlan? plan = null;
            string roundId;
            lock (_roundLock)
            {
                if (_phase != Phase.Joining || (expectedRoundId != null && _roundId != expectedRoundId)) return;
                roundId = _roundId;
                if (_players.Count > 0)
                {
                    plan = PlatformRoundPlanner.Plan(PlayersPerPad(), settings.SecondsBetweenFalls, settings.EnableSuspense, Random);
                    _plan = plan;
                    _phase = Phase.Falling;
                    _fallsStartedUtc = DateTime.UtcNow;
                    token = _roundCts?.Token ?? CancellationToken.None;
                }
            }

            if (plan == null)
            {
                await EndRoundAsync(roundId, "empty", results: null);
                return;
            }

            await BroadcastAsync("falls");
            liveGamesNotifier?.NotifyStateChanged();
            RoundTask = Task.Run(async () =>
            {
                try
                {
                    await Delay(TimeSpan.FromMilliseconds(plan.TotalMs), token);
                    await FinishRoundAsync(roundId, token);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Platforms Roulette round failed to finish");
                }
            }, CancellationToken.None);
        }

        private async Task FinishRoundAsync(string roundId, CancellationToken token)
        {
            var all = await settingsService.GetSettingsAsync();
            List<PlatformPlayerResult> results;
            lock (_roundLock)
            {
                if (_phase != Phase.Falling || _roundId != roundId || _plan == null || token.IsCancellationRequested) return;
                results = ScoreRound(_plan, _players, all.Platform);
                _lastResults = results;
                _phase = Phase.Scoring;
            }

            var roundVars = await RoundVariablesAsync(all);
            foreach (var result in results)
            {
                var vars = new Dictionary<string, string>(roundVars, StringComparer.OrdinalIgnoreCase)
                {
                    ["User"] = result.Player.EventArgs.Name,
                    ["DisplayName"] = result.Player.DisplayName,
                    ["UserId"] = result.Player.UserId,
                    ["Pad"] = result.Player.Pad.ToString(CultureInfo.InvariantCulture),
                    ["PadsOutlasted"] = result.PadsOutlasted.ToString(CultureInfo.InvariantCulture),
                    ["Score"] = result.Score.ToString(CultureInfo.InvariantCulture),
                    ["IsWin"] = result.Won ? "True" : "False"
                };
                await FireTriggerAsync(result.Won ? DefaultCommandEventTypes.PlatformWin : DefaultCommandEventTypes.PlatformLose, result.Player.EventArgs, vars);
                await RecordResultAsync(result, roundId);
            }

            await EndRoundAsync(roundId, "result", results);
        }

        private async Task RecordResultAsync(PlatformPlayerResult result, string roundId)
        {
            var player = result.Player.EventArgs;
            if (player.IsTest) return;
            if (gameScoreService != null)
            {
                await gameScoreService.RecordAsync(new(Records.ScoredGames.Platforms, player, result.Score, result.Won, RoundId: roundId));
            }
            if (result.Won && creditsCollector != null)
            {
                await creditsCollector.RecordCustomEventAsync(
                    Database.Bot.Models.Credits.CreditEventTypes.DropGameWin,
                    player.UserId,
                    player.Name,
                    player.DisplayName,
                    amount: Math.Max(1, result.Score),
                    detail: "Platforms");
            }
        }

        private async Task<Dictionary<string, string>> RoundVariablesAsync(DropGamesSettings all)
        {
            var theme = await DropGameMediaResolver.ResolveAndPrepareThemeAsync(all, _themeOverrideId, all.Platform.ActiveThemeId, emoteService, dropRegistry);
            lock (_roundLock)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Duration"] = _durationSeconds.ToString(CultureInfo.InvariantCulture),
                    ["TriggeredBy"] = _triggeredBy,
                    ["Pads"] = _padCount.ToString(CultureInfo.InvariantCulture),
                    ["PlayerCount"] = _players.Count.ToString(CultureInfo.InvariantCulture),
                    ["Theme"] = theme.Name,
                    ["Game"] = "Platforms Roulette"
                };
            }
        }

        private static CommandEventArgs SystemEventArgs(string triggeredBy) => new()
        {
            Command = CommandName,
            Name = triggeredBy,
            DisplayName = triggeredBy
        };

        private async Task FireTriggerAsync(string eventType, CommandEventArgs eventArgs, Dictionary<string, string> variables)
        {
            try
            {
                await defaultCommandTriggerService.TriggerDefaultCommandEventAsync(CommandName, eventType, eventArgs, variables);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to fire Platforms Roulette {EventType} trigger", eventType);
            }
        }

        public static List<PlatformPlayerResult> ScoreRound(PlatformRoundPlan plan, IEnumerable<PlatformPlayer> players, PlatformRouletteGameSettings settings)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentNullException.ThrowIfNull(players);
            ArgumentNullException.ThrowIfNull(settings);
            return [.. players.Select(p =>
            {
                var won = plan.WinningPad == p.Pad;
                var outlasted = plan.PadsOutlasted(p.Pad);
                var score = (int)Math.Min(int.MaxValue, (long)outlasted * settings.ScorePerPadOutlasted + (won ? settings.WinScore : 0));
                return new PlatformPlayerResult(p, outlasted, won, score);
            })];
        }

        public async Task<DropGameSessionDto?> StopSessionAsync(string? triggeredBy = null)
        {
            string roundId;
            int players;
            lock (_roundLock)
            {
                if (_phase is Phase.Idle or Phase.Scoring) return null;
                _roundCts?.Cancel();
                roundId = _roundId;
                players = _players.Count;
            }

            await _sessionManager.SessionLock.WaitAsync();
            try
            {
                _sessionManager.ExchangeStopSession();
            }
            finally
            {
                _sessionManager.SessionLock.Release();
            }

            await EndRoundAsync(roundId, "stopped", results: null);
            return new DropGameSessionDto { GameType = GameName, IsActive = false, TotalDrops = players };
        }

        private async Task EndRoundAsync(string roundId, string reason, List<PlatformPlayerResult>? results)
        {
            int playerCount;
            lock (_roundLock)
            {
                if (_phase == Phase.Idle || _roundId != roundId || _endingRoundId == roundId) return;
                _endingRoundId = roundId;
                playerCount = _players.Count;
            }

            await BroadcastAsync(reason);

            lock (_roundLock)
            {
                if (_roundId != roundId) return;
                _phase = Phase.Idle;
                _plan = null;
            }

            dropRegistry.SetSessionActive(DropGameType.Platform, false);
            await DropGameBroadcastCoordinator.BroadcastOtherGameStatusAsync(webSocketMessenger, logger, WsTopics.Platform, GameName, isOtherGameActive: false,
                activeGames: DropGameBroadcastCoordinator.GetActiveGameNames(dropRegistry));

            var all = await settingsService.GetSettingsAsync();
            var settings = all.Platform;
            var winners = results?.Where(r => r.Won).ToList() ?? [];
            var summary = FormatWinners(winners, playerCount);
            if (reason != "stopped" && settings.AnnounceSessionStatusInChat && !string.IsNullOrWhiteSpace(settings.SessionEndChatMessageTemplate))
            {
                await ServiceBackbone.SendChatMessage(settings.SessionEndChatMessageTemplate
                    .Replace("{winners_summary}", summary, StringComparison.OrdinalIgnoreCase)
                    .Replace("{winner_count}", winners.Count.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
                    .Replace("{count}", playerCount.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase));
            }

            var endVars = await RoundVariablesAsync(all);
            endVars["PlayerCount"] = playerCount.ToString(CultureInfo.InvariantCulture);
            endVars["WinnerCount"] = winners.Count.ToString(CultureInfo.InvariantCulture);
            endVars["WinningPad"] = winners.Count > 0 ? winners[0].Player.Pad.ToString(CultureInfo.InvariantCulture) : "0";
            endVars["WinnersSummary"] = summary;
            endVars["Stopped"] = reason == "stopped" ? "True" : "False";
            await FireTriggerAsync(DefaultCommandEventTypes.PlatformEnd, SystemEventArgs(_triggeredBy), endVars);

            if (reason != "stopped")
            {
                gamePacingService?.NotifyGameEnded("Platforms Roulette");
            }
            _ = Task.Run(StartNextQueuedRoundAsync, CancellationToken.None);
        }

        public static string FormatWinners(IReadOnlyList<PlatformPlayerResult> winners, int playerCount, int maxListed = 5)
        {
            ArgumentNullException.ThrowIfNull(winners);
            if (playerCount == 0) return "Nobody hopped on a pad this time.";
            if (winners.Count == 0) return "Nobody made it to the last pad!";
            var names = string.Join(", ", winners.Take(maxListed).Select(w => w.Player.DisplayName));
            if (winners.Count > maxListed) names += $" +{winners.Count - maxListed} more";
            return $"{names} survived on pad {winners[0].Player.Pad} with a score of {winners[0].Score}!";
        }

        private async Task StartNextQueuedRoundAsync()
        {
            try
            {
                if (_sessionManager.QueuedCount == 0) return;
                await Delay(QueuedRoundDelay, CancellationToken.None);
                lock (_roundLock)
                {
                    if (_phase != Phase.Idle) return;
                }
                if (_sessionManager.TryDequeueNextQueuedSession(out var next) && next != null)
                {
                    await StartSessionAsync(next.DurationSeconds, next.ThemeOverrideId, next.TriggeredBy);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to start the next queued Platforms Roulette round");
            }
        }

        internal static (int? Pad, string? Emote) ParseInput(string? input, bool allowPadChoice, int padCount)
        {
            var parts = (input ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            int? pad = null;
            var numberIndex = parts.FindIndex(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= padCount);
            if (numberIndex >= 0)
            {
                if (allowPadChoice) pad = int.Parse(parts[numberIndex], CultureInfo.InvariantCulture);
                parts.RemoveAt(numberIndex);
            }
            return (pad, parts.FirstOrDefault());
        }

        private int[] PlayersPerPad()
        {
            var counts = new int[_padCount];
            foreach (var p in _players) counts[p.Pad - 1]++;
            return counts;
        }

        public async Task<object> GetOverlayStateAsync() => await BuildStateAsync("snapshot", null);

        private async Task BroadcastAsync(string eventName, int? playerId = null)
        {
            try
            {
                var payload = JsonSerializer.Serialize(await BuildStateAsync(eventName, playerId), JsonOptions);
                await webSocketMessenger.AddToQueue(WsTopics.Platform, payload);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send Platforms Roulette {Event} to the overlay", eventName);
            }
        }

        private async Task<object> BuildStateAsync(string eventName, int? playerId)
        {
            var all = await settingsService.GetSettingsAsync();
            var settings = all.Platform;
            var theme = await DropGameMediaResolver.ResolveAndPrepareThemeAsync(all, _themeOverrideId, settings.ActiveThemeId, emoteService, dropRegistry);
            var activeGames = DropGameBroadcastCoordinator.GetActiveGameNames(dropRegistry);
            var session = _sessionManager.ActiveSession;

            lock (_roundLock)
            {
                var resultsById = _lastResults?.ToDictionary(r => r.Player.Id);
                return new
                {
                    type = "platform_state",
                    @event = eventName,
                    roundId = _roundId,
                    phase = _phase.ToString().ToLowerInvariant(),
                    padCount = _phase == Phase.Idle && _players.Count == 0 ? settings.PadCount : _padCount,
                    joinedPlayerId = playerId,
                    layout = new
                    {
                        stripPosition = settings.StripPosition.ToString(),
                        trackThicknessPercent = settings.TrackThicknessPercent,
                        padAlpha = settings.PadAlpha,
                        suspense = settings.EnableSuspense
                    },
                    joining = session == null ? null : new
                    {
                        totalMs = session.TotalDurationSeconds * 1000,
                        remainingMs = Math.Max(0, (int)(session.EndsAtUtc - DateTime.UtcNow).TotalMilliseconds)
                    },
                    players = _players.Select(p => new
                    {
                        id = p.Id,
                        name = p.DisplayName,
                        color = p.Color,
                        emoteUrl = p.EmoteUrl,
                        pad = p.Pad,
                        score = resultsById != null && resultsById.TryGetValue(p.Id, out var r) ? r.Score : (int?)null,
                        won = resultsById != null && resultsById.TryGetValue(p.Id, out var w) && w.Won
                    }).ToList(),
                    plan = _plan == null ? null : new
                    {
                        events = _plan.Events.Select(e => new { atMs = e.AtMs, type = e.Type, pads = e.Pads, durationMs = e.DurationMs }),
                        totalMs = _plan.TotalMs,
                        elapsedMs = Math.Max(0, (int)(DateTime.UtcNow - _fallsStartedUtc).TotalMilliseconds)
                    },
                    winningPad = eventName == "result" ? _lastResults?.FirstOrDefault(r => r.Won)?.Player.Pad : null,
                    theme,
                    sounds = DropGameMediaResolver.ResolvePlatformSoundBundle(settings, theme, mediaUploadService),
                    headerConfig = DropGameHeaderConfigDto.FromSettings(settings),
                    activeGames,
                    isOtherGameActive = activeGames.Any(g => !string.Equals(g, GameName, StringComparison.OrdinalIgnoreCase))
                };
            }
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var settings = (await settingsService.GetSettingsAsync()).Platform;
            var firstArg = e.Args.Count > 0 ? e.Args[0] : string.Empty;

            if (e.MeetsRank(settings.ControlCommandMinimumRank))
            {
                if (firstArg.Equals("start", StringComparison.OrdinalIgnoreCase))
                {
                    if (!settings.GameEnabled) return CommandResult.Ok();
                    int? duration = e.Args.Count > 1 && int.TryParse(e.Args[1], out var parsed) ? parsed : null;
                    await StartSessionAsync(duration, triggeredBy: e.DisplayName);
                    return CommandResult.Ok();
                }
                if (firstArg.Equals("go", StringComparison.OrdinalIgnoreCase))
                {
                    await CloseJoiningAsync();
                    return CommandResult.Ok();
                }
                if (firstArg.Equals("stop", StringComparison.OrdinalIgnoreCase))
                {
                    await ClearSessionQueueAsync();
                    await StopSessionAsync(e.DisplayName);
                    return CommandResult.Ok();
                }
            }

            await JoinAsync(e, string.Join(' ', e.Args));
            return CommandResult.Ok();
        }

        public void Dispose()
        {
            _roundCts?.Cancel();
            _roundCts?.Dispose();
            _sessionManager.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
