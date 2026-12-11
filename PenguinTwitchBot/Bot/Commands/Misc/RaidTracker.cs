using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Repository;
using Timer = System.Timers.Timer;

namespace PenguinTwitchBot.Bot.Commands.Misc
{
    public class RaidTracker : BaseCommandService, IHostedService, IRaidTracker
    {
        private readonly ILogger<RaidTracker> _logger;
        private readonly ITwitchService _twitchService;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly PenguinTwitchBot.Services.IRaidRewardService _raidReward;
        private readonly Timer _timer = new(60000);

        public RaidTracker(
            ILogger<RaidTracker> logger,
            IServiceScopeFactory scopeFactory,
            ITwitchService twitchService,
            IServiceBackbone serviceBackbone,
            Application.Notifications.IPenguinDispatcher dispatcher,
            ICommandHandler commandHandler,
            PenguinTwitchBot.Services.IRaidRewardService raidReward
            ) : base(serviceBackbone, commandHandler, "RaidTraicker", dispatcher)
        {
            _scopeFactory = scopeFactory;
            ServiceBackbone.IncomingRaidEvent += OnIncomingRaid;
            _logger = logger;
            _twitchService = twitchService;
            _raidReward = raidReward;
            _timer.Elapsed += UpdateOnlineStatus;
            _timer.Start();
        }

        public async Task<List<RaidHistoryEntry>> GetHistory()
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var history = (await db.RaidHistory.GetAllAsync()).AsQueryable().OrderByDescending(x => x.IsOnline).ThenByDescending(x => x.TotalIncomingRaids).ToList();
                return history;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error Getting Raid History");
            }
            return [];
        }

        public async Task<List<RaidHistoryItem>> GetDisplayHistoryAsync(bool includeLiveTeamMembers)
        {
            var historyEntries = await GetHistory();
            var items = historyEntries.Select(entry => new RaidHistoryItem
            {
                HistoryEntry = entry,
                UserId = entry.UserId,
                Name = entry.Name,
                DisplayName = entry.DisplayName,
                TotalIncomingRaids = entry.TotalIncomingRaids,
                TotalIncomingRaidViewers = entry.TotalIncomingRaidViewers,
                TotalOutgoingRaids = entry.TotalOutgoingRaids,
                TotalOutGoingRaidViewers = entry.TotalOutGoingRaidViewers,
                IsOnline = entry.IsOnline,
                LastIncomingRaid = entry.LastIncomingRaid,
                LastOutgoingRaid = entry.LastOutgoingRaid,
                LastGame = entry.LastGame
            }).ToList();

            if (!includeLiveTeamMembers)
            {
                return items;
            }

            try
            {
                var teamMembers = await _twitchService.GetStreamTeamMembersAsync();
                if (teamMembers.Count == 0)
                {
                    return items;
                }

                var teamByUserId = teamMembers
                    .Where(m => !string.IsNullOrWhiteSpace(m.UserId))
                    .GroupBy(m => m.UserId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var liveStreams = await _twitchService.TryAreStreamsOnlineAsync(teamByUserId.Keys.ToList());
                var lookupSucceeded = liveStreams != null;
                var liveByUserId = (liveStreams ?? [])
                    .Where(s => !string.IsNullOrWhiteSpace(s.UserId))
                    .GroupBy(s => s.UserId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var existingByUserId = new Dictionary<string, RaidHistoryItem>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in items)
                {
                    if (!string.IsNullOrWhiteSpace(item.UserId))
                    {
                        existingByUserId[item.UserId] = item;
                    }

                    if (!string.IsNullOrWhiteSpace(item.UserId) && teamByUserId.TryGetValue(item.UserId, out var teamMember))
                    {
                        item.IsStreamTeamMember = true;
                        item.StreamTeamNames = teamMember.TeamNames;

                        if (lookupSucceeded)
                        {
                            if (liveByUserId.TryGetValue(item.UserId, out var liveStream))
                            {
                                item.IsOnline = true;
                                item.LastGame = liveStream.Game;
                                if (!string.IsNullOrWhiteSpace(liveStream.DisplayName))
                                {
                                    item.DisplayName = liveStream.DisplayName;
                                }
                                if (!string.IsNullOrWhiteSpace(liveStream.UserLogin))
                                {
                                    item.Name = liveStream.UserLogin;
                                }
                            }
                            else
                            {
                                item.IsOnline = false;
                            }
                        }
                    }
                }

                foreach (var liveStream in liveByUserId.Values)
                {
                    if (existingByUserId.ContainsKey(liveStream.UserId))
                    {
                        continue;
                    }

                    if (!teamByUserId.TryGetValue(liveStream.UserId, out var teamMember))
                    {
                        continue;
                    }

                    var login = !string.IsNullOrWhiteSpace(liveStream.UserLogin)
                        ? liveStream.UserLogin
                        : (!string.IsNullOrWhiteSpace(teamMember.UserLogin) ? teamMember.UserLogin : liveStream.UserName);
                    var displayName = !string.IsNullOrWhiteSpace(liveStream.DisplayName)
                        ? liveStream.DisplayName
                        : (!string.IsNullOrWhiteSpace(teamMember.DisplayName) ? teamMember.DisplayName : login);

                    items.Add(new RaidHistoryItem
                    {
                        HistoryEntry = null,
                        UserId = liveStream.UserId,
                        Name = login,
                        DisplayName = displayName,
                        IsOnline = true,
                        LastGame = liveStream.Game,
                        LastIncomingRaid = DateTime.MinValue,
                        LastOutgoingRaid = DateTime.MinValue,
                        IsStreamTeamMember = true,
                        StreamTeamNames = teamMember.TeamNames
                    });
                }

                return items
                    .OrderByDescending(x => x.IsOnline)
                    .ThenByDescending(x => x.IsStreamTeamMember)
                    .ThenByDescending(x => x.TotalIncomingRaids)
                    .ThenBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enriching raid history with live stream team members");
                return items;
            }
        }

        private int _updateRunning;

        private async void UpdateOnlineStatus(object? sender, System.Timers.ElapsedEventArgs e)
        {
            if (Interlocked.CompareExchange(ref _updateRunning, 1, 0) != 0) return;
            try
            {
                await UpdateOnlineStatus();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in RaidTracker UpdateOnlineStatus timer");
            }
            finally
            {
                Volatile.Write(ref _updateRunning, 0);
            }
        }

        public async Task UpdateOnlineStatus()
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                while (true)
                {
                    var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var tenMinsAgo = DateTime.UtcNow.AddMinutes(-10);
                    var raidHistory = await db.RaidHistory.Find(x => x.LastCheckOnline < tenMinsAgo).OrderBy(x => x.LastCheckOnline).Take(100).ToListAsync();
                    if (raidHistory == null || raidHistory.Count == 0) return;
                    var userIds = raidHistory.Select(x => x.UserId);
                    if (userIds == null)
                    {
                        _logger.LogWarning("Got no users ids");
                        return;
                    }

                    var onlineStreams = await _twitchService.AreStreamsOnline(userIds.ToList());
                    foreach (var raidHistoryItem in raidHistory)
                    {
                        var matchingStream = onlineStreams.FirstOrDefault(x => x.UserId == raidHistoryItem.UserId);
                        raidHistoryItem.IsOnline = matchingStream != null;
                        raidHistoryItem.LastCheckOnline = DateTime.UtcNow;
                        if(matchingStream != null)
                        {
                            raidHistoryItem.DisplayName = matchingStream.DisplayName;
                            raidHistoryItem.Name = matchingStream.UserName;
                            raidHistoryItem.LastGame = matchingStream.Game;
                        }
                    }
                    db.RaidHistory.UpdateRange(raidHistory);
                    await db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error Updating Incoming Raid");
            }
        }

        public async Task RemoveRaidHistory(RaidHistoryEntry raidHistoryEntry)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.RaidHistory.Remove(raidHistoryEntry);
            await db.SaveChangesAsync();
        }

        public async Task<int> PruneRaidHistory(DateTime olderThanUtc)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                // A creator is pruned only if their most recent raid interaction (the latest of incoming or outgoing) is older than olderThanUtc
                return await db.RaidHistory.Find(x =>
                    (x.LastIncomingRaid == DateTime.MinValue || x.LastIncomingRaid < olderThanUtc) &&
                    (x.LastOutgoingRaid == DateTime.MinValue || x.LastOutgoingRaid < olderThanUtc)
                ).ExecuteDeleteAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error Pruning Raid History");
                throw;
            }
        }

        private async Task OnIncomingRaid(object? sender, RaidEventArgs e)
        {
            await OnIncomingRaid(e);
        }

        public async Task OnIncomingRaid(RaidEventArgs e)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var userId = await _twitchService.GetUserId(e.Name);
                if(userId == null)
                {
                    _logger.LogWarning("Didn't save raid from {DisplayName} because we couldn't get the users ID.", e.DisplayName);
                    return;
                }
                var raidHistory = await db.RaidHistory.Find(x => x.UserId.Equals(userId)).FirstOrDefaultAsync();
                if (raidHistory == null)
                {
                    raidHistory = new RaidHistoryEntry
                    {
                        UserId = userId
                    };
                }
                raidHistory.TotalIncomingRaids++;
                raidHistory.TotalIncomingRaidViewers += e.NumberOfViewers;
                raidHistory.LastIncomingRaid = DateTime.UtcNow;
                raidHistory.Name = e.Name;
                raidHistory.DisplayName = e.DisplayName;
                var game = await _twitchService.GetCurrentGame(userId);
                raidHistory.LastGame = string.IsNullOrWhiteSpace(game) ? "" : game;
                db.RaidHistory.Update(raidHistory);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error Updating Incoming Raid");
            }
        }


        public override async Task Register()
        {
            var moduleName = "RaidTracker";
            await RegisterDefaultCommand("raid", this, moduleName, Rank.Streamer);
            _logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommandDefaultName(e.Command);
            switch (command)
            {
                case "raid":
                    return await Raid(e.TargetUser);
            }
            return CommandResult.NoOp();
        }

        public async Task<CommandResult> Raid(string targetUser)
        {
            var user = await _twitchService.GetUserByName(targetUser);
            if (user == null)
            {
                await ServiceBackbone.SendChatMessage("Couldn't find that user to raid.");
                return CommandResult.SkipCooldown("Target user not found");
            }

            var isOnline = await _twitchService.IsStreamOnline(user.Id);
            if (isOnline == false)
            {
                await ServiceBackbone.SendChatMessage("That stream is offline");
                return CommandResult.SkipCooldown("Target stream is offline");
            }
            try
            {
                if (!await _twitchService.RaidStreamer(user.Id))
                {
                    // A failed start (e.g. 409 when a raid is already pending) must not announce.
                    // The cooldown still applies so chat behavior is unchanged.
                    _logger.LogWarning("Raid to {DisplayName} did not start; skipping announcement.", user.DisplayName);
                    return CommandResult.Fail("Twitch did not start the raid. A raid may already be pending.", applyCooldown: true);
                }

                await _raidReward.AnnounceRaidInitiatedAsync(user.DisplayName);

                await using (var scope = _scopeFactory.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var raidHistory = await db.RaidHistory.Find(x => x.UserId.Equals(user.Id)).FirstOrDefaultAsync();
                    raidHistory ??= new RaidHistoryEntry
                    {
                        UserId = user.Id,
                        Name = user.Login,
                        DisplayName = user.DisplayName
                    };
                    raidHistory.TotalOutgoingRaids++;
                    raidHistory.TotalOutGoingRaidViewers += await _twitchService.GetViewerCount();
                    raidHistory.LastOutgoingRaid = DateTime.UtcNow;
                    db.RaidHistory.Update(raidHistory);
                    await db.SaveChangesAsync();
                }
                await ServiceBackbone.SendChatMessage($"Starting a raid to {user.DisplayName}, please stick around for the raid!");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting raid.");
            }
            return CommandResult.Ok();
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Started {moduledname}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }
    }
}
