using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Database.Repository;
using System.Collections.Concurrent;
using System.Timers;
using Timer = System.Timers.Timer;

namespace PenguinTwitchBot.Bot.Commands.Features
{
    public class ViewerFeature : BaseCommandService, IHostedService, IViewerFeature
    {
        private readonly ConcurrentDictionary<string, DateTime> _usersLastActive = new();
        private ConcurrentBag<string> _users = new();
        private readonly ConcurrentDictionary<string, DateTime> _lurkers = new();
        private readonly ConcurrentDictionary<string, (Viewer Viewer, DateTime CachedAt)> _viewerCache = new();
        private static readonly TimeSpan ViewerCacheTtl = TimeSpan.FromMinutes(5);

        private readonly ITwitchService _twitchService;
        private readonly ILogger<ViewerFeature> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IFollowTracker? _followTracker;
        private readonly ISubscriptionTracker? _subscriptionTracker;
        private readonly SemaphoreSlim _roleUpdateLock = new(1, 1);
        private readonly Timer _chatterUpdateTimer = new(TimeSpan.FromMinutes(2).TotalMilliseconds);
        private static readonly Prometheus.Gauge ActiveViewers = Prometheus.Metrics.CreateGauge("active_viewers", "Current active viewers in chat");
        private static readonly Prometheus.Gauge CurrentViewers = Prometheus.Metrics.CreateGauge("current_viewers", "Current viewers in chat");

        public ViewerFeature(
            ILogger<ViewerFeature> logger,
            IServiceBackbone serviceBackbone,
            ITwitchService twitchService,
            IServiceScopeFactory scopeFactory,
            Application.Notifications.IPenguinDispatcher dispatcher,
            ICommandHandler commandHandler,
            IFollowTracker? followTracker = null,
            ISubscriptionTracker? subscriptionTracker = null
            ) : base(serviceBackbone, commandHandler, "ViewerFeature", dispatcher)
        {
            _logger = logger;

            serviceBackbone.SubscriptionEvent += OnSubscription;
            serviceBackbone.SubscriptionEndEvent += OnSubscriptionEnd;
            serviceBackbone.CheerEvent += OnCheer;
            serviceBackbone.FollowEvent += OnFollow;
            serviceBackbone.ChannelPointRedeemEvent += OnChannelPointRedeem;

            _twitchService = twitchService;
            _scopeFactory = scopeFactory;
            _followTracker = followTracker;
            _subscriptionTracker = subscriptionTracker;
            if (_subscriptionTracker != null)
            {
                _subscriptionTracker.SyncStateChanged += OnSubscriptionSyncStateChanged;
            }

            _chatterUpdateTimer.Elapsed += OnChatterUpdaterTimerElapsed;
            _chatterUpdateTimer.Start();
            Prometheus.Metrics.DefaultRegistry.AddBeforeCollectCallback(() =>
            {
                GetCurrentViewers();
            });
        }

        

        private int _chatterUpdateRunning;

        private async void OnChatterUpdaterTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            if (Interlocked.CompareExchange(ref _chatterUpdateRunning, 1, 0) != 0) return;
            try
            {
                await UpdateChatters();
                CleanupStaleEntries();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in OnChatterUpdaterTimerElapsed");
            }
            finally
            {
                Volatile.Write(ref _chatterUpdateRunning, 0);
            }
        }

        private void CleanupStaleEntries()
        {
            var cutoff = DateTime.UtcNow.AddHours(-2);
            foreach (var key in _usersLastActive.Keys.ToList())
            {
                if (_usersLastActive.TryGetValue(key, out var lastActive) && lastActive < cutoff)
                    _usersLastActive.TryRemove(key, out _);
            }
            foreach (var key in _lurkers.Keys.ToList())
            {
                if (_lurkers.TryGetValue(key, out var lurkerTime) && lurkerTime < cutoff)
                    _lurkers.TryRemove(key, out _);
            }
        }

        private async Task UpdateChatters()
        {
            try
            {
                var chatters = await _twitchService.GetCurrentChatters();
                _users = new(chatters.Select(x => UsernameNormalizer.Normalize(x.UserLogin)).Distinct());
                foreach (var chatter in chatters)
                {
                    await AddOrUpdateLastSeen(chatter.UserId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating chatters.");
            }
        }

        public async Task<Viewer?> GetViewerById(Guid id)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.Viewers.Find(x => x.Id == id).FirstOrDefaultAsync();
        }

        public async Task SaveViewer(Viewer viewer)
        {
            await UpdateViewer(viewer);
        }

        public async Task<List<Viewer>> SearchForViewer(string name)
        {
            var normalizedName = UsernameNormalizer.Normalize(name);
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.Viewers.Find(x =>
                x.Username.Contains(normalizedName) || x.DisplayName.ToLower().Contains(normalizedName)).ToListAsync();
        }

        public async Task<IReadOnlyList<PreviousNameMatch>> SearchPreviousNames(string name)
        {
            var normalizedName = UsernameNormalizer.Normalize(name);
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var matches = await db.ViewerNameChanges
                .Find(x => x.OldUsername.Contains(normalizedName) || x.OldDisplayName.ToLower().Contains(normalizedName))
                .Join(db.Viewers.Query(), x => x.UserId, x => x.UserId, (change, viewer) => new { change, viewer })
                .OrderByDescending(x => x.change.ChangedAt)
                .AsNoTracking()
                .ToListAsync();
            return matches
                .DistinctBy(x => x.viewer.UserId)
                .Select(x => new PreviousNameMatch(
                    x.viewer,
                    x.change.OldDisplayName.Contains(normalizedName, StringComparison.OrdinalIgnoreCase)
                        ? x.change.OldDisplayName
                        : x.change.OldUsername))
                .ToList();
        }

        public async Task<IReadOnlyList<ViewerNameChange>> GetNameHistory(string userId)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.ViewerNameChanges.Find(x => x.UserId == userId)
                .OrderByDescending(x => x.ChangedAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<List<Viewer>> GetViewersWithRoles()
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.Viewers.Find(x => x.isMod || x.isVip || x.isSub).ToListAsync();
        }

        public async Task<IReadOnlyList<string>> UpdateRoles()
        {
            await _roleUpdateLock.WaitAsync();
            try
            {
                var failed = new List<string>();
                if (!await UpdateEditors()) failed.Add("editors");
                if (!await UpdateModerators()) failed.Add("moderators");
                if (!await UpdateVips()) failed.Add("VIPs");
                if (!await UpdateSubscribers()) failed.Add("subscribers");
                return failed;
            }
            finally
            {
                _roleUpdateLock.Release();
            }
        }


        private async Task AddOrUpdateLastSeen(string userId)
        {
            var viewer = await GetViewerByUserId(userId);
            if (viewer == null)
            {
                await AddBasicUser(userId);
            }
            else
            {
                await UpdateStoredViewer(userId, x => x.LastSeen = DateTime.UtcNow);
            }
        }

        private static async Task<bool> TryReuseExistingRow(IUnitOfWork db, Viewer viewer)
        {
            if (string.IsNullOrEmpty(viewer.UserId)) return false;
            var existing = await db.Viewers.Find(x => x.UserId == viewer.UserId).AsNoTracking().FirstOrDefaultAsync();
            if (existing == null) return false;
            viewer.Id = existing.Id;
            viewer.Title = existing.Title;
            viewer.isEditor |= existing.isEditor;
            return true;
        }

        private async Task UpdateViewer(Viewer viewer)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(viewer.UserId);
            ViewerNameChange? nameChange = null;
            using (await ViewerSaveLocks.AcquireAsync(viewer.UserId))
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var isNew = viewer.Id == Guid.Empty && !await TryReuseExistingRow(db, viewer);

                if (isNew)
                {
                    await db.Viewers.AddAsync(viewer);
                }
                else
                {
                    nameChange = await db.ViewerNameChanges.RecordIfChangedAsync(viewer);
                    db.Viewers.Update(viewer);
                }

                try
                {
                    await db.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (isNew && ex.IsUniqueViolation())
                {
                    // Another writer (e.g. a second instance) inserted this UserId first; update that row instead.
                    _logger.LogWarning("Viewer {UserId} was created concurrently; updating the existing row.", viewer.UserId);
                    await using var retryScope = _scopeFactory.CreateAsyncScope();
                    var retryDb = retryScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    viewer.Id = Guid.Empty;
                    if (!await TryReuseExistingRow(retryDb, viewer)) throw;
                    nameChange = await retryDb.ViewerNameChanges.RecordIfChangedAsync(viewer);
                    retryDb.Viewers.Update(viewer);
                    await retryDb.SaveChangesAsync();
                }
            }
            if (!string.IsNullOrEmpty(viewer.Username))
            {
                _viewerCache.TryRemove(viewer.Username, out _);
            }
            if (nameChange != null)
            {
                _viewerCache.TryRemove(nameChange.OldUsername, out _);
            }
        }

        /// <summary>Saves only what <paramref name="apply"/> changes, so names read earlier are never written back.</summary>
        private async Task UpdateStoredViewer(string userId, Action<Viewer> apply)
        {
            using (await ViewerSaveLocks.AcquireAsync(userId))
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var viewer = await db.Viewers.Find(x => x.UserId == userId).FirstOrDefaultAsync();
                if (viewer == null) return;
                apply(viewer);
                await db.SaveChangesAsync();
                _viewerCache.TryRemove(viewer.Username, out _);
            }
        }

        private async Task OnFollow(object? sender, FollowEventArgs e)
        {
            _logger.LogInformation("{DisplayName} Followed.", e.DisplayName);
            await ServiceBackbone.SendChatMessage($"Thank you for following {e.DisplayName} <3", false);
            UpdateLastActive(e.Username);
        }

        private async Task OnChannelPointRedeem(object? sender, ChannelPointRedeemEventArgs args)
        {
            UpdateLastActive(args.Sender);
            await Task.CompletedTask;
        }

        public async Task<bool> IsFollowerByUserId(string userId) => await GetFollowerByUserIdAsync(userId) != null;

        public async Task<Follower?> GetFollowerAsync(string username)
        {
            var userId = await GetCurrentUserId(username);
            return userId == null ? null : await GetFollowerByUserIdAsync(userId);
        }

        public async Task<Follower?> GetFollowerByUserIdAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return null;
            if (_followTracker != null && await _followTracker.GetCheckLocalTableFirstAsync())
            {
                var persisted = await _followTracker.GetPersistedFollowerByUserIdAsync(userId);
                if (persisted != null)
                {
                    return persisted;
                }
            }

            return await _twitchService.GetUserFollow(userId);
        }

        public async Task<DateTime?> GetUserCreatedAsync(string username)
        {
            DateTime? dateCreated = null;
            try
            {
                var user = await _twitchService.GetUserByName(username);
                if (user != null)
                {
                    dateCreated = user.CreatedAt;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error getting user");
            }
            return dateCreated;
        }

        public List<string> GetActiveViewers()
        {
            var activeViewers = _usersLastActive.Where(kvp => kvp.Value.AddMinutes(15) > DateTime.UtcNow).Select(x => x.Key).ToList();
            ActiveViewers.Set(activeViewers.Count);
            var lurkers = _lurkers.Where(x => x.Value > DateTime.UtcNow.AddHours(-1)).Select(x => x.Key);
            activeViewers.AddRange(lurkers.Where(x => activeViewers.Contains(x, StringComparer.OrdinalIgnoreCase) == false));
            return activeViewers;
        }

        public List<string> GetCurrentViewers()
        {
            var users = _users.ToList();
            CurrentViewers.Set(users.Count);
            var activeViewers = GetActiveViewers();
            users.AddRange(activeViewers.Where(x => users.Contains(x, StringComparer.OrdinalIgnoreCase) == false));
            return [.. users];
        }

        public async Task<Viewer?> GetViewerByUserName(string username)
        {
            var normalizedUsername = UsernameNormalizer.Normalize(username);
            if (_viewerCache.TryGetValue(normalizedUsername, out var cached) && DateTime.UtcNow - cached.CachedAt < ViewerCacheTtl)
            {
                return cached.Viewer;
            }
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var viewer = await db.Viewers.Find(x => x.Username.Equals(normalizedUsername)).FirstOrDefaultAsync();
            if (viewer == null)
            {
                var twitchViewer = await _twitchService.GetUserByName(username);
                if (twitchViewer != null)
                {
                    await AddOrUpdateLastSeen(twitchViewer.Id);
                    viewer = await GetViewerByUserId(twitchViewer.Id);
                }
            }
            if (viewer != null)
            {
                _viewerCache[normalizedUsername] = (viewer, DateTime.UtcNow);
            }
            return viewer;
        }

        public async Task<Viewer?> GetViewerByUserId(string userId)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.Viewers.Find(x => x.UserId.Equals(userId)).FirstOrDefaultAsync();
        }

        public async Task<string> GetDisplayNameByUsername(string username)
        {
            var viewer = await GetViewerByUserName(username);
            return GetDisplayNameForViewer(viewer, username);
        }

        private string GetDisplayNameForViewer(Viewer? viewer, string username)
        {
            return viewer != null ? viewer.DisplayName : username;
        }

        public async Task<string> GetDisplayNameByUserId(string userId, string username)
        {
            var viewer = await GetViewerByUserId(userId);
            return viewer != null ? viewer.DisplayName : username;
        }

        public async Task<string> GetNameWithTitle(string username)
        {
            var viewer = await GetViewerByUserName(username);
            return viewer != null ? viewer.NameWithTitle() : username;
        }

        public async Task<bool> IsSubscriber(string username)
        {
            var viewer = await GetViewerByUserName(username);
            if (viewer == null)
            {
                return false;
            }
            return viewer.isSub;
        }

        public async Task<bool> IsModerator(string username)
        {
            var viewer = await GetViewerByUserName(username);
            if (viewer == null)
            {
                return false;
            }
            return viewer.isMod;
        }

        private async Task OnSubscription(object? sender, SubscriptionEventArgs e)
        {
            if (e.Name == null) return;
            _logger.LogInformation("{name} Subscribed.", e.Name);
            await AddSubscription(e.UserId, e.Name, e.DisplayName);
            UpdateLastActive(e.Name);
        }

        private async Task OnSubscriptionEnd(object? sender, SubscriptionEndEventArgs e)
        {
            if (e.Name == null) return;
            _logger.LogInformation("{name} Unsubscribed", e.Name);
            await RemoveSubscription(e.UserId, e.Name);
        }

        private async Task AddSubscription(string? userId, string username, string? displayName)
        {
            var normalized = UsernameNormalizer.Normalize(username);
            _viewerCache.TryRemove(normalized, out _);
            _viewerCache.TryRemove(username, out _);

            var viewer = string.IsNullOrWhiteSpace(userId)
                ? await GetViewerByUserName(normalized)
                : await GetViewerByUserId(userId);

            if (viewer == null)
            {
                if (string.IsNullOrWhiteSpace(userId))
                {
                    return;
                }

                viewer = new Viewer
                {
                    UserId = userId,
                    Username = normalized,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
                    isSub = true,
                    LastSeen = DateTime.UtcNow
                };
            }
            else
            {
                viewer.Username = normalized;
                viewer.isSub = true;
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    viewer.DisplayName = displayName;
                }
            }

            await UpdateViewer(viewer);
            _logger.LogInformation("{name} Subscription added.", normalized);
        }

        private async Task RemoveSubscription(string? userId, string username)
        {
            var normalized = UsernameNormalizer.Normalize(username);
            _viewerCache.TryRemove(normalized, out _);
            _viewerCache.TryRemove(username, out _);

            var viewer = string.IsNullOrWhiteSpace(userId)
                ? await GetViewerByUserName(normalized)
                : await GetViewerByUserId(userId);

            if (viewer == null) return;
            await UpdateStoredViewer(viewer.UserId, x => x.isSub = false);
            _logger.LogInformation("{name} Subscription removed.", normalized);
        }

        private Task OnCheer(object? sender, CheerEventArgs e)
        {
            if (!e.IsAnonymous)
            {
                UpdateLastActive(e.Name);
            }
            return Task.CompletedTask;
        }

        private void UpdateLastActive(string? sender)
        {
            if (sender == null) return;
            var normalized = UsernameNormalizer.Normalize(sender);
            if (string.IsNullOrWhiteSpace(normalized)) return;
            _usersLastActive[normalized] = DateTime.UtcNow;
        }

        public async Task OnChatMessage(ChatMessageEventArgs e)
        {
            UpdateLastActive(e.Name);
            if (string.IsNullOrWhiteSpace(e.UserId)) return;
            Viewer? viewer = await GetViewerByUserId(e.UserId);

            viewer ??= new Viewer
            {
                UserId = e.UserId
            };
            if (viewer.DisplayName != e.DisplayName) viewer.DisplayName = e.DisplayName;
            var normalizedName = UsernameNormalizer.Normalize(e.Name);
            if (viewer.Username != normalizedName) viewer.Username = normalizedName;
            if (viewer.isMod != e.IsMod) viewer.isMod = e.IsMod;
            if (viewer.isSub != e.IsSub) viewer.isSub = e.IsSub;
            if (viewer.isVip != e.IsVip) viewer.isVip = e.IsVip;
            if (viewer.isBroadcaster != e.IsBroadcaster) viewer.isBroadcaster = e.IsBroadcaster;
            viewer.LastSeen = DateTime.UtcNow;
            await UpdateViewer(viewer);
        }

        private async Task AddBasicUser(string userId)
        {
            var viewer = await GetViewerByUserId(userId);
            if (viewer != null) return;

            var user = await _twitchService.GetUserById(userId);
            if(user == null) return;

            viewer = new Viewer
            {
                DisplayName = user.DisplayName,
                UserId = userId,
                Username = UsernameNormalizer.Normalize(user.Login),
                LastSeen = DateTime.UtcNow
            };
            await UpdateViewer(viewer);
        }

        public async Task<bool> UpdateEditors()
        {
            var editors = await _twitchService.GetEditors();
            if (editors == null)
            {
                _logger.LogWarning("Skipping editor sync because the editor list could not be fetched.");
                return false;
            }

            return await SyncRoleFlag(
                "Editor",
                editors.Select(x => (x.UserId, x.UserLogin, x.UserName)).ToList(),
                x => x.isEditor == true,
                (v, value) => v.isEditor = value);
        }

        public async Task<bool> UpdateModerators()
        {
            var moderators = await _twitchService.GetModerators();
            if (moderators == null)
            {
                _logger.LogWarning("Skipping moderator sync because the moderator list could not be fetched.");
                return false;
            }

            return await SyncRoleFlag(
                "Moderator",
                moderators.Select(x => (x.UserId, x.UserLogin, x.UserName)).ToList(),
                x => x.isMod == true,
                (v, value) => v.isMod = value);
        }

        public async Task<bool> UpdateVips()
        {
            var vips = await _twitchService.GetVips();
            if (vips == null)
            {
                _logger.LogWarning("Skipping VIP sync because the VIP list could not be fetched.");
                return false;
            }

            return await SyncRoleFlag(
                "VIP",
                vips.Select(x => (x.UserId, x.UserLogin, x.UserName)).ToList(),
                x => x.isVip == true,
                (v, value) => v.isVip = value);
        }

        public async Task<bool> UpdateSubscribers()
        {
            BroadcasterSubscriptionsSnapshot snapshot;
            try
            {
                snapshot = await _twitchService.GetBroadcasterSubscriptionsSnapshotAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping subscriber sync because the subscriber list could not be fetched.");
                return false;
            }
            if (snapshot.Subscriptions.Count < snapshot.Total)
            {
                _logger.LogWarning("Skipping subscriber sync because only {Fetched} of {Total} subscribers were fetched.", snapshot.Subscriptions.Count, snapshot.Total);
                return false;
            }

            return await SyncRoleFlag(
                "Subscriber",
                snapshot.Subscriptions.DistinctBy(x => x.UserId).Select(x => (x.UserId, x.UserLogin, x.UserName)).ToList(),
                x => x.isSub == true,
                (v, value) => v.isSub = value);
        }

        private async Task<bool> SyncRoleFlag(
            string roleName,
            List<(string UserId, string Login, string DisplayName)> members,
            System.Linq.Expressions.Expression<Func<Viewer, bool>> isFlagged,
            Action<Viewer, bool> setFlag)
        {
            try
            {
                var hasFlag = isFlagged.Compile();
                var memberIds = new HashSet<string>(members.Select(x => x.UserId));
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                foreach (var member in members)
                {
                    try
                    {
                        var viewer = await db.Viewers.Find(x => x.UserId == member.UserId).FirstOrDefaultAsync();
                        if (viewer == null)
                        {
                            viewer = new Viewer
                            {
                                UserId = member.UserId,
                                Username = UsernameNormalizer.Normalize(member.Login),
                                DisplayName = member.DisplayName
                            };
                            setFlag(viewer, true);
                            await db.Viewers.AddAsync(viewer);
                        }
                        else if (!hasFlag(viewer))
                        {
                            setFlag(viewer, true);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed updating {role} {userlogin}", roleName, LogSanitizer.Clean(member.Login));
                    }
                }

                var flagged = await db.Viewers.Find(isFlagged).ToListAsync();
                foreach (var viewer in flagged.Where(v => !memberIds.Contains(v.UserId)))
                {
                    _logger.LogInformation("Removing {role} {name}", roleName, LogSanitizer.Clean(viewer.Username));
                    setFlag(viewer, false);
                }

                await db.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating {role} list", roleName);
                return false;
            }
            finally
            {
                _viewerCache.Clear();
            }
        }

        public override async Task Register()
        {
            var moduleName = "ViewerFeature";
            await RegisterDefaultCommand("lurk", this, moduleName);
            _logger.LogInformation("Registered {moduleName}", moduleName);
        }

        public override Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommandDefaultName(e.Command);
            if (command.Equals("lurk"))
            {
                var normalizedName = UsernameNormalizer.Normalize(e.Name);
                if (!string.IsNullOrWhiteSpace(normalizedName))
                {
                    _lurkers[normalizedName] = DateTime.UtcNow;
                }
            }
            return Task.FromResult(CommandResult.NoOp());
        }


        // Asks Twitch who has the name now, because a saved viewer may have given it up.
        public async Task<string?> GetCurrentUserId(string username) =>
            await _twitchService.GetUserId(username) ?? await GetViewerId(username);

        public async Task<string?> GetViewerId(string username)
        {
            var dbViewer = await GetViewerByUserName(username);
            if(dbViewer != null && !string.IsNullOrWhiteSpace(dbViewer.UserId))
            {
                return dbViewer.UserId;
            }

            var viewer = await _twitchService.GetUserByName(username);
            if (viewer != null)
            {
                return viewer.Id;
            }
            else 
            {
                return null;
            }
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Starting {moduledname}", ModuleName);
            await UpdateChatters();
            await Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            if (_subscriptionTracker != null)
            {
                _subscriptionTracker.SyncStateChanged -= OnSubscriptionSyncStateChanged;
            }
            _logger.LogInformation("Stopped {moduledname}", ModuleName);
            return Task.CompletedTask;
        }

        private void OnSubscriptionSyncStateChanged()
        {
            if (_subscriptionTracker is { IsSyncInProgress: false })
            {
                _viewerCache.Clear();
            }
        }

    }
}
