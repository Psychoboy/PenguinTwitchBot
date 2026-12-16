using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Extensions;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Database.Repository;
using Google.Apis.YouTube.v3;
using Microsoft.AspNetCore.SignalR;
using Prometheus;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace PenguinTwitchBot.Bot.Commands.Music
{
    public class YtPlayer : BaseCommandService, IHostedService
    {
        private readonly IConfiguration _configuration;
        private readonly IHubContext<YtHub> _hubContext;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<YtPlayer> _logger;
        private readonly IBannedSongService _bannedSongService;
        private readonly ISongCooldownService _songCooldownService;
        private YouTubeService _youtubeService;
        private string? _youtubeApiKey;
        private readonly ICollector<IGauge> SongRequestsInQueue;

        public IGauge SongsInBackupQueueMetric { get; }

        private readonly List<Song> Requests = [];
        static readonly SemaphoreSlim _semaphoreSlim = new(1);
        private readonly SemaphoreSlim _advanceLock = new(1, 1);
        private MusicPlaylist BackupPlaylist = new();
        private const string BackupSongBagKey = "yt_backup_songs";
        private PlayerState State = PlayerState.UnStarted;
        private Song? LastSong = null;
        private Song? CurrentSong = null;
        private Song? NextSong = null;
        private readonly List<Song> RecentlyPlayedSongs = [];
        private readonly List<string> SkipVotes = [];
        private readonly TimeLeft timeLeft = new();

        private static readonly string LastSongList = "LastSongList";
        private const string AdditionalPlaylistsSetting = "AdditionalPlaylists";
        enum PlayerState
        {
            UnStarted = -1,
            Ended = 0,
            Playing = 1,
            Paused = 2,
            Buffer = 3,
            VideoCued = 5
        }

        private class TimeLeft
        {
            public TimeSpan SongTime { get; set; } = new();
            public DateTime StartTime { get; set; } = DateTime.UtcNow;
        }

        public YtPlayer(
            IConfiguration configuration,
            ILogger<YtPlayer> logger,
            IHubContext<YtHub> hubContext,
            IServiceScopeFactory scopeFactory,
            IServiceBackbone serviceBackbone,
            Application.Notifications.IPenguinDispatcher dispatcher,
            ICommandHandler commandHandler,
            IBannedSongService bannedSongService,
            ISongCooldownService songCooldownService
        ) : base(serviceBackbone, commandHandler, "YtPlayer", dispatcher)
        {
            _configuration = configuration;
            _hubContext = hubContext;
            _scopeFactory = scopeFactory;
            _logger = logger;
            _bannedSongService = bannedSongService;
            _songCooldownService = songCooldownService;
            _youtubeService = CreateYouTubeService();
            _youtubeApiKey = _configuration["youtubeApi"];
            Microsoft.Extensions.Primitives.ChangeToken.OnChange(_configuration.GetReloadToken, () =>
            {
                var key = _configuration["youtubeApi"];
                if (key == _youtubeApiKey) return;
                _youtubeApiKey = key;
                _youtubeService = CreateYouTubeService();
            });
            SongRequestsInQueue = Prometheus.Metrics.WithManagedLifetime(TimeSpan.FromHours(2)).CreateGauge("song_requests_in_queue", "Song Requests in Queue", labelNames: ["viewer"]).WithExtendLifetimeOnUse();
            SongsInBackupQueueMetric = Prometheus.Metrics.CreateGauge("songs_in_backup_queue", "Songs in Backup Queue");
        }

        private YouTubeService CreateYouTubeService()
        {
            return new YouTubeService(new Google.Apis.Services.BaseClientService.Initializer
            {
                ApiKey = _configuration["youtubeApi"],
                ApplicationName = "PenguinTwitchBot"
            });
        }

        private void IncrementSong(Song? song)
        {
            if (song == null) return;
            SongRequestsInQueue.WithLabels(song.RequestedBy).Inc();
        }

        private void DecrementSong(Song? song)
        {
            if (song == null) return;
            SongRequestsInQueue.WithLabels(song.RequestedBy).Dec();
        }

        public async Task<string> GetNextSong()
        {
            Song? song = null;
            List<Song> recentlyPlayedSongs = [];
            try
            {
                await _semaphoreSlim.WaitAsync();
                if (Requests.Count > 0)
                {
                    song = Requests.First();
                    Requests.RemoveAt(0);
                    LastSong = CurrentSong?.CreateDeepCopy();
                    if(LastSong != null)
                    {
                        RecentlyPlayedSongs.Add(LastSong.CreateDeepCopy());
                        if (RecentlyPlayedSongs.Count > 10)
                        {
                            RecentlyPlayedSongs.RemoveAt(0);
                        }
                        recentlyPlayedSongs = [.. RecentlyPlayedSongs];
                    }
                    CurrentSong = song?.CreateDeepCopy();
                    NextSong = Requests.FirstOrDefault()?.CreateDeepCopy();
                    SkipVotes.Clear();
                    DecrementSong(song);
                }
            }
            finally
            {
                _semaphoreSlim.Release();
            }
            if (song != null)
            {
                await UpdateRequestedSongsState();
                await _hubContext.Clients.All.SendAsync("CurrentSongUpdate", CurrentSong);
                await SendLastPlayedSongs(recentlyPlayedSongs);
                return song.SongId;
            }

            if (BackupPlaylist.Songs.Count == 0)
            {
                await LoadBackupList();
            }

            var distinctSongs = GetDistinctBackupSongs();
            var randomSong = distinctSongs.NextFromShuffleBag(BackupSongBagKey, s => s.SongId);
            if (randomSong == null) return "";
            SongsInBackupQueueMetric.Set(ShuffleBag.GetRemainingCount(BackupSongBagKey));
            randomSong.RequestedBy = ServiceBackbone.BotName ?? "TheBot";
            LastSong = CurrentSong?.CreateDeepCopy();
            try
            {
                await _semaphoreSlim.WaitAsync();
                if (LastSong != null)
                {
                    RecentlyPlayedSongs.Add(LastSong.CreateDeepCopy());
                    if (RecentlyPlayedSongs.Count > 10)
                    {
                        RecentlyPlayedSongs.RemoveAt(0);
                    }
                    recentlyPlayedSongs = [.. RecentlyPlayedSongs];
                }
            }
            finally
            {
                _semaphoreSlim.Release();
            }
            await SendLastPlayedSongs(recentlyPlayedSongs);
            CurrentSong = randomSong.CreateDeepCopy();
            NextSong = null;
            SkipVotes.Clear();
            await _hubContext.Clients.All.SendAsync("CurrentSongUpdate", CurrentSong);
            await UpdateRequestedSongsState();
            return randomSong.SongId;
        }

        public Song? GetCurrentSong()
        {
            return CurrentSong?.CreateDeepCopy();
        }

        private async Task LoadBackupList()
        {
            var defaultPlaylistId = await GetDefaultPlaylistId();
            var additionalIds = await GetAdditionalPlaylistIds();
            var selectedPlaylistIds = new HashSet<Guid>();
            if (defaultPlaylistId.HasValue && defaultPlaylistId.Value != Guid.Empty)
                selectedPlaylistIds.Add(defaultPlaylistId.Value);
            foreach (var id in additionalIds)
                selectedPlaylistIds.Add(id);

            if (selectedPlaylistIds.Count == 0)
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var playList = (await db.Playlists.GetAsync(orderBy: x => x.OrderBy(y => y.Id), includeProperties: "Songs")).FirstOrDefault();
                if (playList != null && playList.Songs != null && playList.Songs.Count > 0)
                {
                    playList.Songs = playList.Songs
                        .Where(s => !string.IsNullOrWhiteSpace(s.SongId))
                        .DistinctBy(s => s.SongId, StringComparer.Ordinal)
                        .ToList();
                    BackupPlaylist = playList;
                    await UpdateRequestedSongsState();
                    await _hubContext.Clients.All.SendAsync("UpdateCurrentPlaylist", BackupPlaylist);
                    UpdateUnplayedSongs();
                    return;
                }
            }
            else
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var allSongs = new Dictionary<string, Song>(StringComparer.Ordinal);
                foreach (var playlistId in selectedPlaylistIds)
                {
                    var playList = (await db.Playlists.GetAsync(filter: x => x.Id == playlistId, includeProperties: "Songs")).FirstOrDefault();
                    if (playList != null && playList.Songs != null)
                    {
                        foreach (var s in playList.Songs)
                        {
                            if (!string.IsNullOrWhiteSpace(s.SongId) && !allSongs.ContainsKey(s.SongId))
                                allSongs.Add(s.SongId, s.CreateDeepCopy());
                        }
                    }
                }
                if (allSongs.Count > 0)
                {
                    var distinctSongs = allSongs.Values.ToList();
                    if (selectedPlaylistIds.Count == 1 && defaultPlaylistId.HasValue && selectedPlaylistIds.Contains(defaultPlaylistId.Value))
                    {
                        var singlePlaylist = (await db.Playlists.GetAsync(filter: x => x.Id == defaultPlaylistId.Value, includeProperties: "Songs")).FirstOrDefault();
                        if (singlePlaylist != null)
                        {
                            singlePlaylist.Songs = distinctSongs;
                            BackupPlaylist = singlePlaylist;
                        }
                        else
                        {
                            BackupPlaylist = new MusicPlaylist { Id = defaultPlaylistId.Value, Name = "Multi Playlist", Songs = distinctSongs };
                        }
                    }
                    else
                    {
                        BackupPlaylist = new MusicPlaylist { Id = defaultPlaylistId ?? Guid.Empty, Name = "Multi Playlist", Songs = distinctSongs };
                    }
                    await UpdateRequestedSongsState();
                    await _hubContext.Clients.All.SendAsync("UpdateCurrentPlaylist", BackupPlaylist);
                    UpdateUnplayedSongs();
                    return;
                }
            }

            BackupPlaylist = new MusicPlaylist { Name = "Default Playlist", Songs = [] };
            try
            {
                foreach (var starterSongId in new[] { "ZyhrYis509A", "EAwWPadFsOA" })
                {
                    if (await GetSong(starterSongId) is { } song)
                        BackupPlaylist.Songs.Add(song);
                }
            }
            catch (Exception ex) when (ex is Google.GoogleApiException or HttpRequestException)
            {
                _logger.LogWarning("Could not load the starter songs from YouTube. Check the YouTube API key in Settings > Integrations. {Message}", ex.Message);
            }
            UpdateUnplayedSongs();
        }

        private void UpdateUnplayedSongs()
        {
            var distinctSongs = GetDistinctBackupSongs();
            ShuffleBag.Sync(BackupSongBagKey, distinctSongs, s => s.SongId);
            SongsInBackupQueueMetric.Set(ShuffleBag.GetRemainingCount(BackupSongBagKey));
        }

        private List<Song> GetDistinctBackupSongs()
        {
            return BackupPlaylist.Songs
                .Where(s => !string.IsNullOrWhiteSpace(s.SongId))
                .DistinctBy(s => s.SongId, StringComparer.Ordinal)
                .ToList();
        }

        public async Task UpdateState(int state)
        {
            var newState = (PlayerState)state;
            _logger.LogDebug("Player State {State}", state);
            if (newState == PlayerState.Ended)
            {
                await SongEnded(null);
                return;
            }

            this.State = newState;

            if (State == PlayerState.Paused)
            {
                if (timeLeft.SongTime.Ticks > 0)
                {
                    timeLeft.SongTime -= DateTime.UtcNow - timeLeft.StartTime;
                    timeLeft.StartTime = DateTime.UtcNow;
                    timeLeft.SongTime = timeLeft.SongTime.Ticks < 0 ? new() : timeLeft.SongTime;
                }
            }
            else if (State == PlayerState.Playing)
            {
                if (timeLeft.SongTime.Ticks > 0)
                {
                    timeLeft.StartTime = DateTime.UtcNow;
                }
            }

        }

        public async Task SongEnded(string? videoId)
        {
            await _advanceLock.WaitAsync();
            try
            {
                if (!string.IsNullOrWhiteSpace(videoId) &&
                    CurrentSong != null &&
                    !string.Equals(CurrentSong.SongId, videoId, StringComparison.Ordinal))
                {
                    _logger.LogDebug("Ignoring stale SongEnded for {VideoId}; current song is {CurrentSongId}", videoId, CurrentSong.SongId);
                    return;
                }

                this.State = PlayerState.Ended;
                await PlayNextSongInternal();
            }
            finally
            {
                _advanceLock.Release();
            }
        }

        public async Task PlayNextSong()
        {
            await _advanceLock.WaitAsync();
            try
            {
                await PlayNextSongInternal();
            }
            finally
            {
                _advanceLock.Release();
            }
        }

        private async Task PlayNextSongInternal()
        {
            await _hubContext.Clients.All.SendAsync("PlayVideo", await GetNextSong());
            if (CurrentSong != null)
            {
                timeLeft.SongTime = CurrentSong.Duration;
                timeLeft.StartTime = DateTime.UtcNow;
            }
            else
            {
                timeLeft.SongTime = new();
                timeLeft.StartTime = DateTime.UtcNow;
            }
        }

        public async Task Pause()
        {
            if (State == PlayerState.Playing)
            {
                await _hubContext.Clients.All.SendAsync("Pause");
            }
            else
            {
                await _hubContext.Clients.All.SendAsync("Play");
            }
        }

        private TimeSpan GetCurrentSongTimeLeft()
        {
            if (timeLeft.SongTime.Ticks <= 0) return new();
            if (State == PlayerState.Paused)
            {
                return timeLeft.SongTime;
            }
            return timeLeft.SongTime - (DateTime.UtcNow - timeLeft.StartTime);
        }

        public async Task SongError(object errorCode)
        {
            var errorCodeText = errorCode?.ToString() ?? "unknown";
            var errorMeaning = errorCodeText switch
            {
                "2" => "Invalid Parameter",
                "5" => "HTML5 Player Error",
                "100" => "Video Not Found",
                "101" => "Embedding Restricted",
                "150" => "Embedding Restricted",
                _ => "Unknown Error"
            };

            var currentSongInfo = CurrentSong == null
                ? "No current song"
                : $"Current song: {CurrentSong.Title} ({CurrentSong.SongId}) https://youtu.be/{CurrentSong.SongId}";

            _logger.LogWarning("Error with song {errorCode} ({errorMeaning}). {currentSongInfo}", errorCodeText, errorMeaning, currentSongInfo);
            if (CurrentSong != null && !CurrentSong.RequestedBy.Equals(ServiceBackbone.BotName ?? "TheBot"))
            {
                await ServiceBackbone.SendChatMessage(CurrentSong.RequestedBy, $"Could not play your song {CurrentSong.Title} due to an error. Skipping...");
            }
            await PlayNextSong();
        }

        public async Task<MusicPlaylist> CurrentPlaylist()
        {
            if (this.BackupPlaylist.Songs.Count == 0)
            {
                await LoadBackupList();
            }
            return this.BackupPlaylist;
        }
        public async Task<List<MusicPlaylist>> Playlists()
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return [.. await db.Playlists.GetAllAsync()];
        }

        public async Task SetPlaylists(Guid? defaultPlaylistId, List<Guid> additionalPlaylistIds)
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                var lastPlaylist = await db.Settings.Find(x => x.Name.Equals(LastSongList)).FirstOrDefaultAsync();
                if (defaultPlaylistId.HasValue && defaultPlaylistId.Value != Guid.Empty)
                {
                    if (lastPlaylist == null)
                    {
                        lastPlaylist = new Setting { Name = LastSongList, DataType = Setting.DataTypeEnum.String, StringSetting = defaultPlaylistId.Value.ToString() };
                        await db.Settings.AddAsync(lastPlaylist);
                    }
                    else
                    {
                        lastPlaylist.DataType = Setting.DataTypeEnum.String;
                        lastPlaylist.StringSetting = defaultPlaylistId.Value.ToString();
                        db.Settings.Update(lastPlaylist);
                    }
                }
                else if (lastPlaylist != null)
                {
                    db.Settings.Remove(lastPlaylist);
                }

                var filteredAdditional = (additionalPlaylistIds ?? []).Distinct().Where(id => !defaultPlaylistId.HasValue || id != defaultPlaylistId.Value).ToList();
                var additionalSetting = await db.Settings.Find(x => x.Name.Equals(AdditionalPlaylistsSetting)).FirstOrDefaultAsync();
                if (additionalSetting == null)
                {
                    additionalSetting = new Setting { Name = AdditionalPlaylistsSetting, DataType = Setting.DataTypeEnum.String, StringSetting = string.Join(",", filteredAdditional) };
                    await db.Settings.AddAsync(additionalSetting);
                }
                else
                {
                    additionalSetting.DataType = Setting.DataTypeEnum.String;
                    additionalSetting.StringSetting = string.Join(",", filteredAdditional);
                    db.Settings.Update(additionalSetting);
                }

                await db.SaveChangesAsync();
            }

            await LoadBackupList();
        }

        public async Task RefreshUnplayedSongs()
        {
            ShuffleBag.Reset(BackupSongBagKey);
            await LoadBackupList();
        }

        public async Task<Dictionary<Guid, string>> GetPlaylistsContainingSong(string songId, List<Guid>? playlistIds = null)
        {
            var result = new Dictionary<Guid, string>();
            if (string.IsNullOrEmpty(songId))
                return result;

            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            List<MusicPlaylist> playlists;
            if (playlistIds != null && playlistIds.Count > 0)
            {
                var distinctIds = playlistIds.Distinct().ToList();
                playlists = await db.Playlists.GetAsync(filter: x => distinctIds.Contains(x.Id), includeProperties: "Songs");
            }
            else
            {
                playlists = await db.Playlists.GetAsync(includeProperties: "Songs");
            }

            foreach (var playList in playlists)
            {
                if (playList.Id != Guid.Empty && playList.Songs != null && playList.Songs.Any(s => s.SongId == songId))
                {
                    result[playList.Id] = playList.Name;
                }
            }
            return result;
        }

        public async Task<List<Guid>> GetAdditionalPlaylistIds()
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = await db.Settings.Find(x => x.Name.Equals(AdditionalPlaylistsSetting)).FirstOrDefaultAsync();
            if (setting == null || string.IsNullOrEmpty(setting.StringSetting))
                return new List<Guid>();
            return setting.StringSetting.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(s => Guid.TryParse(s, out _))
                .Select(Guid.Parse).ToList();
        }

        public async Task<Guid?> GetDefaultPlaylistId()
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = await db.Settings.Find(x => x.Name.Equals(LastSongList)).FirstOrDefaultAsync();
            if (setting == null) return null;
            if (Guid.TryParse(setting.StringSetting, out var guid))
                return guid;
            return null;
        }

        public async Task<MusicPlaylist?> GetPlayList(Guid id)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return (await db.Playlists.GetAsync(x => x.Id == id, includeProperties: "Songs")).FirstOrDefault();
        }

        public async Task DeletePlaylist(Guid id)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var playList = (await db.Playlists.GetAsync(x => x.Id == id, includeProperties: "Songs")).FirstOrDefault();
            if (playList == null) return;
            db.Playlists.Remove(playList);
            await db.SaveChangesAsync();
        }

        public async Task CreatePlaylist(string name)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var playList = new MusicPlaylist { Name = name };
            db.Playlists.Add(playList);
            await db.SaveChangesAsync();
        }

        public enum SongAdmissionStatus
        {
            Added,
            Banned,
            OnCooldown,
            NotFound
        }

        public enum StealSongStatus
        {
            Added,
            AlreadyInPlaylist,
            NoDefaultPlaylist,
            NoSong
        }

        public async Task AddSongToRequests(string url)
        {
            await AddSongToRequestsWithResultAsync(url);
        }

        public async Task<SongAdmissionStatus> AddSongToRequestsWithResultAsync(string url)
        {
            var searchResult = YouTubeUrlHelper.ExtractVideoId(url) ?? url;
            var bannedSong = await _bannedSongService.GetBannedSongAsync(searchResult);
            if (bannedSong != null)
            {
                _logger.LogWarning("Refused to queue banned song {SongId}.", bannedSong.SongId);
                await _bannedSongService.RaiseBannedSongRequestedAsync(bannedSong, ServiceBackbone.BroadcasterName, url);
                return SongAdmissionStatus.Banned;
            }

            var cooldownSettings = await _songCooldownService.GetSettingsAsync();
            if (cooldownSettings.Enabled)
            {
                var activeCooldown = await _songCooldownService.GetActiveCooldownAsync(searchResult);
                if (activeCooldown != null)
                {
                    _logger.LogWarning("Refused to queue song on cooldown {SongId}.", LogSanitizer.Clean(searchResult));
                    return SongAdmissionStatus.OnCooldown;
                }
            }

            var song = await GetSongByLinkOrId(url);
            if (song == null)
            {
                _logger.LogWarning("Song was null.");
                return SongAdmissionStatus.NotFound;
            }
            song.RequestedBy = ServiceBackbone.BroadcasterName;
            return await AddSongToQueueWithResultAsync(song);
        }

        public async Task<bool> AddSongToQueue(Song song)
        {
            if (song == null) return false;
            return await AddSongToQueueWithResultAsync(song) == SongAdmissionStatus.Added;
        }

        public async Task<SongAdmissionStatus> AddSongToQueueWithResultAsync(Song song)
        {
            if (song == null) return SongAdmissionStatus.NotFound;

            var bannedSong = await _bannedSongService.GetBannedSongAsync(song.SongId);
            if (bannedSong != null)
            {
                _logger.LogWarning("Refused to queue banned song {SongId}.", bannedSong.SongId);
                await _bannedSongService.RaiseBannedSongRequestedAsync(bannedSong, song.RequestedBy, song.SongId);
                return SongAdmissionStatus.Banned;
            }

            var cooldownSettings = await _songCooldownService.GetSettingsAsync();
            if (cooldownSettings.Enabled)
            {
                var activeCooldown = await _songCooldownService.GetActiveCooldownAsync(song.SongId);
                if (activeCooldown != null)
                {
                    _logger.LogWarning("Refused to queue song on cooldown {SongId}.", LogSanitizer.Clean(song.SongId));
                    return SongAdmissionStatus.OnCooldown;
                }
            }

            var result = await AddSongToRequests(song);
            return result != null ? SongAdmissionStatus.Added : SongAdmissionStatus.OnCooldown;
        }

        public async Task MoveSongToNext(string songId)
        {
            Song? song;
            try
            {
                await _semaphoreSlim.WaitAsync();
                song = Requests.Where(x => x.SongId == songId).FirstOrDefault();
                if (song == null) return;
                Requests.Remove(song);
                Requests.Insert(0, song);
            }
            finally
            {
                _semaphoreSlim.Release();
            }
            NextSong = song?.CreateDeepCopy();
            await UpdateRequestedSongsState();
        }

        public override async Task Register()
        {
            var moduleName = "MusicPlayer";
            await RegisterDefaultCommand("lastsong", this, moduleName);
            await RegisterDefaultCommand("song", this, moduleName);
            await RegisterDefaultCommand("currentsong", this, moduleName);
            await RegisterDefaultCommand("nextsong", this, moduleName);
            await RegisterDefaultCommand("skip", this, moduleName);
            await RegisterDefaultCommand("voteskip", this, moduleName);
            await RegisterDefaultCommand("veto", this, moduleName, Rank.Moderator);
            await RegisterDefaultCommand("pause", this, moduleName, Rank.Streamer);
            await RegisterDefaultCommand("wrongsong", this, moduleName);
            await RegisterDefaultCommand("wrong", this, moduleName);
            await RegisterDefaultCommand("sr", this, moduleName);
            await RegisterDefaultCommand("priority", this, moduleName, userCooldown: 1800);
            await RegisterDefaultCommand("importpl", this, moduleName, Rank.Streamer);
            await RegisterDefaultCommand("loadpl", this, moduleName, Rank.Streamer);
            await RegisterDefaultCommand("stealsong", this, moduleName, Rank.Streamer);
            _logger.LogInformation("Registered commands for {moduleName}", moduleName);
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            switch (command.CommandProperties.CommandName)
            {
                case "lastsong":
                    await SayLastSong(e);
                    return CommandResult.Ok();
                case "song":
                case "currentsong":
                    await SaySong(e);
                    return CommandResult.Ok();
                case "nextsong":
                    await SayNextSong(e);
                    return CommandResult.Ok();


                case "skip":
                case "voteskip":
                    return await VoteSkipSong(e);
                case "veto":
                    try
                    {
                        await _semaphoreSlim.WaitAsync();
                        if (CurrentSong != null)
                        {
                            // Keep track of songs vetoed to see if any songs want to be removed.
                            await File.AppendAllTextAsync("vetoed.txt", $"{DateTime.Now:d} {DateTime.Now:t} - {CurrentSong.SongId} - {CurrentSong.Title}\n");
                            var cooldownSettings = await _songCooldownService.GetSettingsAsync();
                            if (cooldownSettings.ExemptSkippedVetoed)
                            {
                                await _songCooldownService.ClearCooldownAsync(CurrentSong.SongId);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error vetoing song");
                    }
                    finally                    {
                        _semaphoreSlim.Release();
                    }
                    await PlayNextSong();

                    return CommandResult.Ok();
                case "pause":
                    await Pause();
                    return CommandResult.Ok();
                case "wrongsong":
                case "wrong":
                    return await WrongSong(e);
                case "sr":
                    return await SongRequest(e);
                case "priority":
                    return await MovePriority(e);
                case "importpl":
                    return await ImportPlaylist(e);
                case "loadpl":
                    await LoadPlaylist(e);
                    return CommandResult.Ok();

                case "stealsong":
                    await StealCurrentSong();
                    return CommandResult.Ok();
            }
            return CommandResult.NoOp();
        }

        public async Task RemoveSongFromPlaylist(Song requestedSong, Guid playlistId)
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var playList = (await db.Playlists.GetAsync(filter: x => x.Id == playlistId, includeProperties: "Songs")).FirstOrDefault();

                if (playList != null && playList.Songs != null)
                {
                    var matchingDbSongs = playList.Songs.Where(x => x.SongId == requestedSong.SongId || (requestedSong.Id != Guid.Empty && x.Id == requestedSong.Id)).ToList();
                    foreach (var song in matchingDbSongs)
                    {
                        playList.Songs.Remove(song);
                        db.Songs.Remove(song);
                    }
                    await db.SaveChangesAsync();
                }
            }

            await LoadBackupList();
        }

        public async Task RemoveSong(Song requestedSong)
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var dbSongs = await db.Songs.Find(x => x.SongId == requestedSong.SongId || (requestedSong.Id != Guid.Empty && x.Id == requestedSong.Id)).ToListAsync();
                if (dbSongs.Count > 0)
                {
                    db.Songs.RemoveRange(dbSongs);
                    await db.SaveChangesAsync();
                }
            }

            if (BackupPlaylist.Songs.Any(x => x.SongId == requestedSong.SongId || (requestedSong.Id != Guid.Empty && x.Id == requestedSong.Id)))
            {
                BackupPlaylist.Songs.RemoveAll(x => x.SongId == requestedSong.SongId || (requestedSong.Id != Guid.Empty && x.Id == requestedSong.Id));
                UpdateUnplayedSongs();
            }

            await _hubContext.Clients.All.SendAsync("UpdateCurrentPlaylist", BackupPlaylist);
        }

        public bool SongExistsInBackupList(Song song)
        {
            if (BackupPlaylist.Songs.Count == 0) return false;
            return BackupPlaylist.Songs.Where(x => x.SongId.Equals(song.SongId)).Any();
        }

        public async Task StealCurrentSong()
        {
            if (BackupPlaylist.Songs.Count == 0) return;
            if (CurrentSong == null) return;
            if (BackupPlaylist.Id == Guid.Empty) return;
            if (BackupPlaylist.Songs.Where(x => x.SongId.Equals(CurrentSong.SongId)).Any())
            {
                await ServiceBackbone.SendChatMessage("Song is already in the list.");
                return;
            }
            await StealSong(CurrentSong);
        }

        public async Task<bool> StealSong(Song? song)
        {
            return await StealSongWithResultAsync(song) == StealSongStatus.Added;
        }

        public async Task<StealSongStatus> StealSongWithResultAsync(Song? song)
        {
            if (song == null) return StealSongStatus.NoSong;
            if (BackupPlaylist.Id == Guid.Empty) return StealSongStatus.NoDefaultPlaylist;
            if (BackupPlaylist.Songs.Any(x => string.Equals(x.SongId, song.SongId, StringComparison.Ordinal)))
            {
                return StealSongStatus.AlreadyInPlaylist;
            }
            var songToSteal = song.CreateDeepCopy();
            songToSteal.Id = Guid.Empty;
            songToSteal.RequestedBy = ServiceBackbone.BotName ?? "TheBot";
            songToSteal.MusicPlaylistId = BackupPlaylist.Id;
            BackupPlaylist.Songs.Add(songToSteal);
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                db.Songs.Add(songToSteal);
                await db.SaveChangesAsync();
            }
            UpdateUnplayedSongs();
            await _hubContext.Clients.All.SendAsync("UpdateCurrentPlaylist", BackupPlaylist);
            return StealSongStatus.Added;
        }

        private async Task<CommandResult> WrongSong(CommandEventArgs e)
        {
            if (e.Command.Equals("wrong") && e.Arg.StartsWith("song") == false) return CommandResult.Ok();
            Song? song;
            try
            {
                await _semaphoreSlim.WaitAsync();
                song = Requests.Where(x => x.RequestedBy.Equals(e.DisplayName)).LastOrDefault();
            }
            finally { _semaphoreSlim.Release(); }
            if (song != null)
            {
                await _songCooldownService.ClearCooldownAsync(song.SongId);
                await RemoveSongRequest(song);
                await UpdateRequestedSongsState();
                await ServiceBackbone.ResponseWithMessage(e, $"Song {song.Title} was removed");
                return CommandResult.Ok();
            }
            await ServiceBackbone.ResponseWithMessage(e, "No songs founds");
            return CommandResult.SkipCooldown("No song found to remove");
        }

        private async Task<int> GetSongRequestedCount(Song song)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var SongRequestMetrics = scope.ServiceProvider.GetRequiredService<Metrics.SongRequests>();
            return await SongRequestMetrics.GetRequestedCount(song);
        }

        public async Task RemoveSongRequest(Song requestedSong)
        {
            Song? song;
            try
            {
                await _semaphoreSlim.WaitAsync();
                song = Requests.Where(x => x.SongId.Equals(requestedSong.SongId)).FirstOrDefault();
            }
            finally { _semaphoreSlim.Release(); }
            if (song != null)
            {
                try
                {
                    await _semaphoreSlim.WaitAsync();
                    Requests.Remove(song);
                }
                finally { _semaphoreSlim.Release(); }
                await _songCooldownService.ClearCooldownAsync(song.SongId);
                DecrementSong(song);
                await UpdateRequestedSongsState();
            }
        }

        private async Task<CommandResult> VoteSkipSong(CommandEventArgs e)
        {
            if (SkipVotes.Contains(e.Name))
            {
                return CommandResult.SkipCooldown("Already voted to skip");
            }
            SkipVotes.Add(e.Name);
            if (SkipVotes.Count >= 3)
            {
                await ServiceBackbone.SendChatMessage($"{e.DisplayName} voted to skip the song and was the 3rd vote. Skipping song.");
                if (CurrentSong != null)
                {
                    var cooldownSettings = await _songCooldownService.GetSettingsAsync();
                    if (cooldownSettings.ExemptSkippedVetoed)
                    {
                        await _songCooldownService.ClearCooldownAsync(CurrentSong.SongId);
                    }
                }
                await PlayNextSong();
                return CommandResult.Ok();
            }

            await ServiceBackbone.SendChatMessage($"{e.DisplayName} is trying to skip the current song. {3 - SkipVotes.Count} more votes needed.");
            return CommandResult.Ok();
        }

        private async Task SayNextSong(CommandEventArgs e)
        {
            var nextSong = NextSong?.CreateDeepCopy();
            if (nextSong == null)
            {
                await ServiceBackbone.ResponseWithMessage(e, "There currently is no next song requested.");
                return;
            }
            await ServiceBackbone.ResponseWithMessage(e, $"The next song is [{nextSong.Title}] requested by {nextSong.RequestedBy} from https://youtu.be/{nextSong.SongId} it has been requested {await GetSongRequestedCount(nextSong)} times");
        }

        private async Task SaySong(CommandEventArgs e)
        {
            var currentSong = CurrentSong?.CreateDeepCopy();
            if (currentSong == null)
            {
                await ServiceBackbone.ResponseWithMessage(e, "There currently is no current song.");
                return;
            }
            await ServiceBackbone.ResponseWithMessage(e, $"The current song is [{currentSong.Title}] requested by {currentSong.RequestedBy} from https://youtu.be/{currentSong.SongId} it has been requested {await GetSongRequestedCount(currentSong)} times");
        }

        private async Task SayLastSong(CommandEventArgs e)
        {
            var lastSong = LastSong?.CreateDeepCopy();
            if (lastSong == null)
            {
                await ServiceBackbone.ResponseWithMessage(e, "There currently is no known last song.");
                return;
            }
            await ServiceBackbone.ResponseWithMessage(e, $"The last song was [{lastSong.Title}] requested by {lastSong.RequestedBy} from https://youtu.be/{lastSong.SongId} it has been requested {await GetSongRequestedCount(lastSong)} times");
        }

        private async Task LoadPlaylist(CommandEventArgs e)
        {
            await LoadPlayList(e.Arg);
        }

        public async Task LoadPlayList(string name)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var playListId = await db.Playlists.Find(y => y.Name.Equals(name)).Select(x => x.Id).FirstOrDefaultAsync();
            if (playListId != Guid.Empty)
            {
                await LoadPlayList(playListId);
            }

        }

        public async Task LoadPlayList(Guid id)
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var playList = (await db.Playlists.GetAsync(filter: x => x.Id == id, includeProperties: "Songs")).FirstOrDefault();
                if (playList == null)
                {
                    await ServiceBackbone.SendChatMessage("No playlist found");
                    return;
                }
                ShuffleBag.Reset(BackupSongBagKey);
                var distinctSongs = playList.Songs
                    .Where(s => !string.IsNullOrWhiteSpace(s.SongId))
                    .DistinctBy(s => s.SongId, StringComparer.Ordinal)
                    .Select(s => s.CreateDeepCopy())
                    .ToList();
                BackupPlaylist = new MusicPlaylist
                {
                    Id = playList.Id,
                    Name = playList.Name,
                    Songs = distinctSongs
                };
                var lastPlaylist = await db.Settings.Find(x => x.Name.Equals(LastSongList)).FirstOrDefaultAsync();
                lastPlaylist ??= new Setting
                {
                    Name = LastSongList
                };
                lastPlaylist.StringSetting = playList.Id.ToString();

                db.Settings.Update(lastPlaylist);
                await db.SaveChangesAsync();
            }
            UpdateUnplayedSongs();
            await _hubContext.Clients.All.SendAsync("UpdateCurrentPlaylist", BackupPlaylist);
        }

        private async Task<CommandResult> ImportPlaylist(CommandEventArgs e)
        {
            if (e.Args.Count < 2) return CommandResult.SkipCooldown("Missing playlist arguments");
            try
            {
                await ServiceBackbone.SendChatMessage("Importing Playlist");
                var playListName = e.Args[0];
                var playListFile = e.Args[1];
                if (string.IsNullOrEmpty(playListFile) || string.IsNullOrWhiteSpace(playListName))
                {
                    await ServiceBackbone.SendChatMessage("Invalid playlist name or file name");
                    return CommandResult.Ok();
                }

                if (File.Exists($"Playlists/{playListFile}") == false)
                {
                    await ServiceBackbone.SendChatMessage("File doesn't exists");
                    return CommandResult.Ok();
                }

                var songLinks = await File.ReadAllLinesAsync($"Playlists/{playListFile}");
                if (songLinks.Length <= 1)
                {
                    await ServiceBackbone.SendChatMessage("No songs in playlist");
                    return CommandResult.Ok();
                }

                MusicPlaylist? playList;
                await using (var scope = _scopeFactory.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    playList = await db.Playlists.Find(x => x.Name.Equals(playListName)).FirstOrDefaultAsync();
                    playList ??= new MusicPlaylist()
                    {
                        Name = playListName
                    };
                }

                var totalSongs = songLinks.Length;
                var importedSongs = 0;

                foreach (var songLink in songLinks)
                {
                    var song = await GetSongByLinkOrId(songLink);
                    if (song == null)
                    {
                        continue;
                    }
                    if (playList.Songs.Where(x => x.SongId.Equals(song.SongId)).FirstOrDefault() != null)
                    {
                        continue;
                    }
                    song.RequestedBy = ServiceBackbone.BotName ?? "TheBot";
                    importedSongs++;
                    _logger.LogInformation("Imported {importedSongs}/{totalSongs} songs", importedSongs, totalSongs);
                    playList.Songs.Add(song);
                }

                await using (var scope = _scopeFactory.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    db.Playlists.Update(playList);
                    await db.SaveChangesAsync();
                }
                await ServiceBackbone.SendChatMessage($"Imported Playlist {playList.Name} with {playList.Songs.Count} songs");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to import");
                await ServiceBackbone.SendChatMessage("Failed to import playlist");
            }
            return CommandResult.Ok();
        }

        public async Task<int> ImportYouTubePlaylist(string playlistName, string youtubePlaylistUrl)
        {
            var playlistId = ExtractYouTubePlaylistId(youtubePlaylistUrl);
            if (string.IsNullOrWhiteSpace(playlistId))
                throw new ArgumentException("Could not extract a valid YouTube playlist ID from the provided URL.");

            MusicPlaylist playList;
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                playList = await db.Playlists.Find(x => x.Name.Equals(playlistName)).FirstOrDefaultAsync()
                    ?? new MusicPlaylist { Name = playlistName };
            }

            // Step 1: collect all video IDs from the YouTube playlist via pagination
            var videoIds = new List<string>();
            string? nextPageToken = null;
            try
            {
                do
                {
                    var request = _youtubeService.PlaylistItems.List("snippet");
                    request.PlaylistId = playlistId;
                    request.MaxResults = 50;
                    if (nextPageToken != null) request.PageToken = nextPageToken;

                    var response = await request.ExecuteAsync();
                    nextPageToken = response.NextPageToken;

                    foreach (var item in response.Items)
                    {
                        var videoId = item.Snippet?.ResourceId?.VideoId;
                        if (!string.IsNullOrWhiteSpace(videoId))
                            videoIds.Add(videoId);
                    }
                } while (nextPageToken != null);
            }
            catch (Google.GoogleApiException apiEx) when (apiEx.Error?.Errors?.Any(e => e.Reason == "playlistNotFound") == true)
            {
                throw new InvalidOperationException("Playlist not found. It may be private, deleted, or the ID is incorrect.", apiEx);
            }

            _logger.LogInformation("YouTube playlist import: found {total} video IDs in playlist", videoIds.Count);

            // Step 2: batch-fetch video details 50 at a time (Videos.List accepts comma-separated IDs)
            var existingIds = playList.Songs.Select(s => s.SongId).ToHashSet();
            var importedSongs = 0;

            for (var i = 0; i < videoIds.Count; i += 50)
            {
                var batchIds = videoIds.Skip(i).Take(50).ToList();
                var newIds = batchIds.Where(id => !existingIds.Contains(id)).ToList();

                // Log any that are already in the playlist
                foreach (var skipped in batchIds.Where(id => existingIds.Contains(id)))
                    _logger.LogDebug("YouTube playlist import: skipping {videoId} - already in playlist", skipped);

                if (newIds.Count == 0) continue;

                var videoRequest = _youtubeService.Videos.List("snippet,contentDetails,status");
                videoRequest.Id = string.Join(",", newIds);
                var videoResponse = await videoRequest.ExecuteAsync();

                // Find IDs the API returned nothing for (private/deleted/unavailable)
                var returnedIds = videoResponse.Items.Select(v => v.Id).ToHashSet();
                foreach (var missing in newIds.Where(id => !returnedIds.Contains(id)))
                    _logger.LogWarning("YouTube playlist import: skipping {videoId} - not returned by API (video may be private, deleted, or region-restricted)", missing);

                foreach (var item in videoResponse.Items)
                {
                    if (item.ContentDetails == null)
                    {
                        _logger.LogWarning("YouTube playlist import: skipping {videoId} - contentDetails missing from API response", item.Id);
                        continue;
                    }

                    // Log and skip age-restricted content
                    if (item.ContentDetails.ContentRating?.YtRating?.Equals("ytAgeRestricted") == true)
                    {
                        _logger.LogWarning("YouTube playlist import: skipping {videoId} '{title}' - age restricted (ytAgeRestricted)", item.Id, item.Snippet?.Title);
                        continue;
                    }
                    if (item.AgeGating?.Restricted == true)
                    {
                        _logger.LogWarning("YouTube playlist import: skipping {videoId} '{title}' - age gated", item.Id, item.Snippet?.Title);
                        continue;
                    }

                    // Log and skip videos that are not public
                    var privacyStatus = item.Status?.PrivacyStatus;
                    if (!string.IsNullOrEmpty(privacyStatus) && !privacyStatus.Equals("public", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("YouTube playlist import: skipping {videoId} '{title}' - privacy status is '{status}'", item.Id, item.Snippet?.Title, privacyStatus);
                        continue;
                    }

                    // Log and skip embeddable=false (some licensed music blocks embedding/API playback)
                    if (item.Status?.Embeddable == false)
                    {
                        _logger.LogWarning("YouTube playlist import: skipping {videoId} '{title}' - not embeddable (may be blocked for API/external playback)", item.Id, item.Snippet?.Title);
                        continue;
                    }

                    TimeSpan length = new();
                    if (Iso8601DurationHelper.Duration.TryParse(item.ContentDetails.Duration, out var duration))
                        length = new TimeSpan((int)duration.Hours, (int)duration.Minutes, (int)duration.Seconds);

                    var song = new Song
                    {
                        Title = item.Snippet?.Title ?? item.Id,
                        Duration = length,
                        SongId = item.Id,
                        RequestedBy = ServiceBackbone.BotName ?? "TheBot"
                    };
                    playList.Songs.Add(song);
                    existingIds.Add(item.Id);
                    importedSongs++;
                    _logger.LogInformation("YouTube playlist import: {importedSongs}/{total} - {title}", importedSongs, videoIds.Count, song.Title);
                }
            }

            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                db.Playlists.Update(playList);
                await db.SaveChangesAsync();
            }

            return importedSongs;
        }

        private static string? ExtractYouTubePlaylistId(string input)
        {
            input = input.Trim();
            if (!input.Contains('/'))
                return input; // treat raw input as playlist ID

            if (Uri.TryCreate(input, UriKind.Absolute, out var uri))
            {
                var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
                var listParam = query["list"];
                if (!string.IsNullOrWhiteSpace(listParam))
                    return listParam;
            }
            return null;
        }

        private async Task<Song?> GetSongByLinkOrId(string songLink)
        {
            songLink = songLink.Trim();
            var songId = YouTubeUrlHelper.ExtractVideoId(songLink) ?? await GetSongId(songLink);
            if (string.IsNullOrWhiteSpace(songId))
            {
                return null;
            }
            var song = await GetSong(songId);
            return song;
        }

        private async Task<CommandResult> MovePriority(CommandEventArgs e)
        {
            List<Song> backwardsRequest;
            try
            {
                await _semaphoreSlim.WaitAsync();
                backwardsRequest = [.. Requests];
            }
            finally { _semaphoreSlim.Release(); }
            backwardsRequest.Reverse();
            Song? foundSong = null;
            foreach (var song in backwardsRequest)
            {
                if (song.RequestedBy.Equals(e.DisplayName))
                {
                    await MoveSongToNext(song.SongId);
                    foundSong = song;
                    break;
                }
            }
            if (foundSong != null)
            {
                await ServiceBackbone.ResponseWithMessage(e, string.Format("{0} was moved to next song.", foundSong.Title));
                return CommandResult.Ok();
            }
            else
            {
                await ServiceBackbone.ResponseWithMessage(e, "couldn't find a song to prioritize for ya.");
                return CommandResult.SkipCooldown("No song found to prioritize");
            }
        }

        private async Task<CommandResult> SongRequest(CommandEventArgs e)
        {
            var songsInQueue = 0;
            try
            {
                await _semaphoreSlim.WaitAsync();
                songsInQueue = Requests.Where(x => x.RequestedBy.Equals(e.DisplayName)).Count();
            }
            finally { _semaphoreSlim.Release(); }
            if (songsInQueue >= 30)
            {
                await ServiceBackbone.ResponseWithMessage(e, "You already have your quota(30) of songs in the queue.");
                return CommandResult.SkipCooldown("Song request quota reached");
            }
            var searchResult = await ResolveVideoIdAsync(e.Arg);
            if (string.IsNullOrWhiteSpace(searchResult))
            {
                await ServiceBackbone.ResponseWithMessage(e, "Could not get or had an issue finding your song request");
                return CommandResult.SkipCooldown("Song not found");
            }
            var bannedTask = _bannedSongService.GetBannedSongAsync(searchResult);
            var settingsTask = _songCooldownService.GetSettingsAsync();
            var bannedSong = await bannedTask;
            var cooldownSettings = await settingsTask;
            if (bannedSong != null)
            {
                await _bannedSongService.RaiseBannedSongRequestedAsync(bannedSong, e.DisplayName, e.Arg);
                return CommandResult.SkipCooldown("Song is banned");
            }

            if (cooldownSettings.Enabled)
            {
                var activeCooldown = await _songCooldownService.GetActiveCooldownAsync(searchResult);
                if (activeCooldown != null)
                {
                    if (cooldownSettings.MessageEnabled)
                    {
                        var remaining = activeCooldown.CooldownExpiresAt - DateTime.UtcNow;
                        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
                        var songTitle = !string.IsNullOrWhiteSpace(activeCooldown.Title) && !activeCooldown.Title.Equals(searchResult, StringComparison.Ordinal)
                            ? activeCooldown.Title
                            : (await GetSong(searchResult, e.DisplayName, sendChatResponse: false))?.Title ?? searchResult;
                        var msg = string.Format(cooldownSettings.Message, songTitle, remaining.ToFriendlyString());
                        await ServiceBackbone.ResponseWithMessage(e, msg);
                    }
                    return CommandResult.SkipCooldown("Song is on cooldown");
                }
            }
            Song? songInQueue = null;
            try
            {
                await _semaphoreSlim.WaitAsync();
                songInQueue = Requests.Where(x => x.SongId.Equals(searchResult)).FirstOrDefault();
            }
            finally { _semaphoreSlim.Release(); }

            if (songInQueue == null && CurrentSong != null)
            {
                songInQueue = CurrentSong.SongId.Equals(searchResult) ? CurrentSong : null;
            }

            if (songInQueue != null)
            {
                await ServiceBackbone.ResponseWithMessage(e, $"That song is already in the queue.");
                return CommandResult.SkipCooldown("Song already in queue");
            }
            var song = await GetSong(searchResult, e.DisplayName);
            if (song == null)
            {
                return CommandResult.Ok();
            }
            if (song.Duration > new TimeSpan(0, 10, 0) || song.Duration == new TimeSpan(0, 0, 0))
            {
                await ServiceBackbone.ResponseWithMessage(e, string.Format("Your song is to long or is live. Max is 10 minutes and yours is: {0:c}", song.Duration));
                return CommandResult.Ok();
            }

            List<Song> currentRequestedSongs;
            int requestCount;
            try
            {
                await _semaphoreSlim.WaitAsync();
                currentRequestedSongs = [.. Requests];
                requestCount = Requests.Count;
            }
            finally { _semaphoreSlim.Release(); }

            var timeToWait = new TimeSpan(currentRequestedSongs.Sum(r => r.Duration.Ticks));
            timeToWait += GetCurrentSongTimeLeft();
            var songRequestedCount = await AddSongToRequests(song);
            if (songRequestedCount == null) return CommandResult.Ok();
            if (e.IsWhisper) return CommandResult.Ok();

            requestCount++;
            await ServiceBackbone.SendChatMessageWithTitle(e.Name, string.Format("{0} was added in position #{1}, you have a total of {2} requested. Will play in ~{3}. It has been requested {4} times.", song.Title, requestCount, songsInQueue + 1, timeToWait.ToFriendlyString(), songRequestedCount));
            return CommandResult.Ok();
        }

        /// <summary>Returns the times the song has been requested, or null when it was rejected.</summary>
        private async Task<int?> AddSongToRequests(Song song)
        {
            var bannedSong = await _bannedSongService.GetBannedSongAsync(song.SongId);
            if (bannedSong != null)
            {
                _logger.LogWarning("Refused to queue banned song {SongId}.", bannedSong.SongId);
                await _bannedSongService.RaiseBannedSongRequestedAsync(bannedSong, song.RequestedBy, song.SongId);
                return null;
            }

            var cooldownSettings = await _songCooldownService.GetSettingsAsync();
            if (cooldownSettings.Enabled)
            {
                var cooldown = await _songCooldownService.AddCooldownAsync(
                    song.SongId,
                    song.Title,
                    TimeSpan.FromMinutes(cooldownSettings.CooldownMinutes),
                    song.RequestedBy);
                if (cooldown == null) return null;
            }

            try
            {
                await _semaphoreSlim.WaitAsync();
                Requests.Add(song);
            }
            finally { _semaphoreSlim.Release(); }
            IncrementSong(song);
            await UpdateRequestedSongsState();
            NextSong ??= song;
            await using var scope = _scopeFactory.CreateAsyncScope();
            var creditsCollector = scope.ServiceProvider.GetService<Bot.Overlay.Credits.ICreditsEventCollector>();
            if (creditsCollector != null &&
                !string.IsNullOrWhiteSpace(song.RequestedBy) &&
                !song.RequestedBy.Equals(ServiceBackbone.BotName ?? "TheBot", StringComparison.OrdinalIgnoreCase))
            {
                await creditsCollector.RecordCustomEventAsync(
                    Database.Bot.Models.Credits.CreditEventTypes.SongRequest,
                    userId: null,
                    username: song.RequestedBy,
                    displayName: song.RequestedBy,
                    amount: 1,
                    detail: song.Title);
            }
            var SongRequestMetrics = scope.ServiceProvider.GetRequiredService<Metrics.SongRequests>();
            return await SongRequestMetrics.IncrementSongCount(song);
        }

        private async Task<string?> ResolveVideoIdAsync(string input)
        {
            var id = YouTubeUrlHelper.ExtractVideoId(input);
            if (id == null) return await GetSongId(input);

            // A bare 11-character word could be a title rather than an id.
            if (input.Trim().Length == 11 && !await VideoExistsAsync(id))
            {
                return await GetSongId(input);
            }
            return id;
        }

        private async Task<bool> VideoExistsAsync(string videoId)
        {
            try
            {
                var request = _youtubeService.Videos.List("id");
                request.Id = videoId;
                var response = await request.ExecuteAsync();
                return response?.Items?.Count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Video existence check failed for {VideoId}", videoId);
                return true;
            }
        }

        // Shared so TCP/TLS connections are reused; a new client per request is slow on high-latency links.
        private static readonly HttpClient SearchClient = new() { Timeout = TimeSpan.FromSeconds(15) };

        public const string DefaultSongLookupUrl = "https://decapi.me/youtube/videoid?search={0}";
        public const string SongLookupUrlSetting = "YouTube:SongLookupUrl";

        public const string SongLookupJsonPathSetting = "YouTube:SongLookupJsonPath";
        public const string SongLookupApiFallbackSetting = "YouTube:SongLookupApiFallback";

        private static readonly System.Text.RegularExpressions.Regex WatchIdRegex = new(@"[?&]v=([A-Za-z0-9_-]{11})", System.Text.RegularExpressions.RegexOptions.Compiled);

        private async Task<string> GetSongId(string searchTerm)
        {
            var id = await LookupViaUrlAsync(searchTerm);
            if (id != null) return id;

            if (_configuration.GetValue(SongLookupApiFallbackSetting, false))
            {
                try
                {
                    var request = _youtubeService.Search.List("id");
                    request.Q = searchTerm;
                    request.Type = "video";
                    request.MaxResults = 1;
                    var response = await request.ExecuteAsync();
                    return response.Items?.FirstOrDefault()?.Id?.VideoId ?? string.Empty;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "YouTube API search fallback failed");
                }
            }
            return string.Empty;
        }

        private async Task<string?> LookupViaUrlAsync(string searchTerm)
        {
            var template = _configuration[SongLookupUrlSetting];
            if (string.IsNullOrWhiteSpace(template) || !template.Contains("{0}"))
                template = DefaultSongLookupUrl;
            try
            {
                var url = template.Trim().Replace("{0}", Uri.EscapeDataString(searchTerm));
                var body = (await SearchClient.GetStringAsync(url)).Trim();
                var jsonPath = _configuration[SongLookupJsonPathSetting];
                var value = string.IsNullOrWhiteSpace(jsonPath) ? body : ReadJsonPath(body, jsonPath.Trim());
                return NormalizeVideoId(value);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException or System.Text.Json.JsonException)
            {
                _logger.LogWarning(ex, "Song lookup request failed");
                return null;
            }
        }

        public static string? NormalizeVideoId(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var match = WatchIdRegex.Match(value);
            return match.Success ? match.Groups[1].Value : YouTubeUrlHelper.ExtractVideoId(value);
        }

        /// <summary>Reads a value using a path like items[0].id.videoId.</summary>
        public static string? ReadJsonPath(string json, string path)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var current = doc.RootElement;
            foreach (var part in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                var bracket = part.IndexOf('[');
                var name = bracket >= 0 ? part[..bracket] : part;
                if (name.Length > 0)
                {
                    if (current.ValueKind != System.Text.Json.JsonValueKind.Object || !current.TryGetProperty(name, out current))
                        return null;
                }
                while (bracket >= 0)
                {
                    var end = part.IndexOf(']', bracket);
                    if (end < 0 || !int.TryParse(part[(bracket + 1)..end], out var index)
                        || current.ValueKind != System.Text.Json.JsonValueKind.Array
                        || index < 0 || index >= current.GetArrayLength())
                        return null;
                    current = current[index];
                    bracket = part.IndexOf('[', end);
                }
            }
            return current.ValueKind == System.Text.Json.JsonValueKind.String ? current.GetString() : current.ToString();
        }

        private async Task<Song?> GetSong(string youtubeId, string? displayName = null, bool sendChatResponse = true)
        {
            var ytRequest = _youtubeService.Videos.List("snippet,contentDetails");
            ytRequest.Id = youtubeId;

            var ytResponse = await ytRequest.ExecuteAsync();
            if (ytResponse != null && ytResponse.Items.Count > 0)
            {
                var item = ytResponse.Items.First();
                TimeSpan length = new();
                if (item.ContentDetails.ContentRating.YtRating?.Equals("ytAgeRestricted") == true)
                {
                    if (sendChatResponse) await ServiceBackbone.SendChatMessage("That song can not be played due to restrictions.");
                    return null;
                }
                if (item.AgeGating != null && item.AgeGating.Restricted == true)
                {
                    if (sendChatResponse) await ServiceBackbone.SendChatMessage("That song can not be played due to restrictions.");
                    return null;
                }
                if (Iso8601DurationHelper.Duration.TryParse(item.ContentDetails.Duration, out var duration))
                {
                    length = new TimeSpan((int)duration.Hours, (int)duration.Minutes, (int)duration.Seconds);
                }

                var song = new Song
                {
                    Title = item.Snippet.Title,
                    Duration = length,
                    SongId = youtubeId
                };
                if (displayName != null) song.RequestedBy = displayName;
                return song;
            }
            if (displayName != null)
            {
                if (sendChatResponse) await ServiceBackbone.SendChatMessage(displayName, "Could not get or had an issue finding your song request");
            }
            return null;
        }

        public async Task<List<Song>> GetRequestedSongs()
        {
            try
            {
                await _semaphoreSlim.WaitAsync();
                return [.. Requests];
            }
            finally { _semaphoreSlim.Release(); }
        }

        public async Task<List<Song>> GetRecentlyPlayedSongs()
        {
            try
            {
                await _semaphoreSlim.WaitAsync();
                List<Song> songs = [.. RecentlyPlayedSongs.Select(x => x.CreateDeepCopy())];
                songs.Reverse();
                return songs;
            }
            finally { _semaphoreSlim.Release(); }
        }

        private async Task UpdateRequestedSongsState()
        {
            List<Song> requests;
            try
            {
                await _semaphoreSlim.WaitAsync();
                requests = [.. Requests];
            }
            finally { _semaphoreSlim.Release(); }
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            if (requests.Count == 0)
            {
                db.SongRequestViewItems.RemoveRange(db.SongRequestViewItems.GetAll());
                await SendSongRequests(requests);
                await db.SaveChangesAsync();
                return;
            }
            db.SongRequestViewItems.RemoveRange(db.SongRequestViewItems.GetAll());
            foreach (var request in requests)
            {
                var item = new SongRequestViewItem
                {
                    Duration = request.Duration,
                    RequestedBy = request.RequestedBy,
                    SongId = request.SongId,
                    Title = request.Title
                };
                db.SongRequestViewItems.Add(item);
            }
            await SendSongRequests(requests);
            await db.SaveChangesAsync();
        }

        private async Task SendSongRequests(List<Song> requests)
        {
            await _hubContext.Clients.All.SendAsync("CurrentSongRequests", requests);
        }

        private Task SendLastPlayedSongs(List<Song> songs)
        {
            return _hubContext.Clients.All.SendAsync("LastPlayedSongs", songs);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            // Rebuild service on each feature start/restart so updated settings are applied.
            _youtubeService.Dispose();
            _youtubeService = CreateYouTubeService();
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
