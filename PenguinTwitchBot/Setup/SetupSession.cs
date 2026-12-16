using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using Npgsql;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.TwitchApi.Auth;

namespace PenguinTwitchBot.Setup;

/// <summary>Holds the answers given so far and writes them to the secrets file only when setup completes.</summary>
public sealed class SetupSession
{
    private const string SqlitePrefix = "Data Source=";
    private static readonly TimeSpan SignInLifetime = TimeSpan.FromMinutes(10);

    private sealed record PendingSignIn(string ClientId, SetupAccount Account, string RedirectUri, bool OtherBrowser, DateTimeOffset Expires);
    private sealed record StreamerSignIn(string AccessToken, string RefreshToken, TwitchAuthenticatedUser User);

    private readonly ISettingsFileManager _settings;
    private readonly IAuthClient _authClient;
    private readonly string _secretsFile;
    private readonly ILogger<SetupSession> _logger;
    private readonly ConcurrentDictionary<string, PendingSignIn> _pending = new();
    private readonly SemaphoreSlim _finishLock = new(1, 1);
    private readonly Lock _answersLock = new();
    private readonly string? _requiredProvider;
    private readonly string _savedProvider;
    private readonly string _savedSqlite;
    private readonly string _savedPostgres;
    private readonly bool _hasWebAuth;

    private string _clientId;
    private string _clientSecret;
    private bool _twitchAppChanged;
    private string? _streamerLogin;
    private StreamerSignIn? _newStreamer;
    private string? _botLogin;
    private bool _botChanged;
    private string? _signInError;
    private bool _finished;

    public SetupSession(ISettingsFileManager settings, IAuthClient authClient, string secretsFile, ILogger<SetupSession> logger, string? databaseProviderOverride = null)
    {
        _settings = settings;
        _authClient = authClient;
        _secretsFile = secretsFile;
        _logger = logger;
        IsRerun = File.Exists(secretsFile);

        var saved = IsRerun ? JObject.Parse(File.ReadAllText(secretsFile)) : [];
        string Read(string path) => saved.SelectToken(path)?.ToString() ?? string.Empty;

        _clientId = Read("twitchClientId");
        _clientSecret = Read("twitchClientSecret");
        _hasWebAuth = Read("webauth").Length > 0;
        _requiredProvider = string.IsNullOrWhiteSpace(databaseProviderOverride) ? null : NormalizeProvider(databaseProviderOverride);
        _savedProvider = (_requiredProvider ?? NormalizeProvider(Read("Database.Provider"))) == "postgres" ? "postgres" : "sqlite";
        _savedSqlite = Read("ConnectionStrings.SqliteConnection");
        _savedPostgres = Read("ConnectionStrings.PostgresConnection");

        if (Read("twitchRefreshToken").Length > 0) _streamerLogin = NullIfEmpty(Read("broadcaster"));
        if (Read("twitchBotAccessToken").Length > 0) _botLogin = NullIfEmpty(Read("botName"));
    }

    public bool IsRerun { get; }

    public SetupState GetState(string origin) => new(
        Authorized: true,
        IsRerun: IsRerun,
        RedirectUri: $"{origin}/redirect",
        RedirectUriAllowed: IsRedirectAllowed(origin),
        ClientId: _clientId,
        HasClientSecret: _clientSecret.Length > 0,
        StreamerLogin: _streamerLogin,
        BotLogin: _botLogin,
        SignInError: _signInError,
        Database: new SetupDatabaseState(_savedProvider, StripSqlitePrefix(_savedSqlite), _savedPostgres.Length > 0));

    public async Task SetTwitchAppAsync(TwitchAppRequest request)
    {
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        var clientSecret = request.ClientSecret?.Trim() ?? string.Empty;
        var clientChanged = !clientId.Equals(_clientId, StringComparison.Ordinal);

        if (clientId.Length == 0 || clientId.Any(char.IsWhiteSpace))
            throw new SetupException("Enter the Client ID from your Twitch application.");
        if (clientSecret.Length == 0)
        {
            if (clientChanged || _clientSecret.Length == 0)
                throw new SetupException("Enter the Client Secret from your Twitch application.");
            clientSecret = _clientSecret;
        }

        await RequestAppTokenAsync(clientId, clientSecret);

        lock (_answersLock)
        {
            clientChanged = clientId != _clientId;
            _twitchAppChanged |= clientChanged || clientSecret != _clientSecret;
            _clientId = clientId;
            _clientSecret = clientSecret;
            if (clientChanged)
            {
                // Twitch grants permission to one Client ID, so earlier sign-ins are worthless for a new one.
                _streamerLogin = _botLogin = null;
                _newStreamer = null;
                _pending.Clear();
            }
        }
    }

    public string BeginSignIn(SetupAccount account, bool otherBrowser, string origin)
    {
        if (_clientId.Length == 0 || _clientSecret.Length == 0)
            throw new SetupException("Enter your Twitch application details first.");

        _signInError = null;
        foreach (var expired in _pending.Where(p => p.Value.Expires < DateTimeOffset.UtcNow)) _pending.TryRemove(expired);

        var state = RandomNumberGenerator.GetHexString(32);
        var redirectUri = $"{origin}/redirect";
        _pending[state] = new PendingSignIn(_clientId, account, redirectUri, otherBrowser, DateTimeOffset.UtcNow.Add(SignInLifetime));

        var scopes = account == SetupAccount.Bot ? TwitchScopes.Bot : TwitchScopes.Streamer;
        return "https://id.twitch.tv/oauth2/authorize" +
               $"?client_id={Uri.EscapeDataString(_clientId)}" +
               $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
               "&response_type=code" +
               $"&scope={string.Join("+", scopes)}" +
               $"&state={state}" +
               "&force_verify=true";
    }

    /// <returns>Null when the link is unknown or expired; otherwise who signed in and whether it was in another browser.</returns>
    public async Task<(bool OtherBrowser, string? Login)?> FinishSignInAsync(string? state, string? code, string? error)
    {
        if (string.IsNullOrEmpty(state) || !_pending.TryRemove(state, out var pending) || pending.Expires < DateTimeOffset.UtcNow)
        {
            _signInError = "That sign-in link has expired or was already used. Please try again.";
            return null;
        }

        if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(code))
        {
            _signInError = "Twitch sign-in was cancelled. Please try again and choose Authorize.";
            return (pending.OtherBrowser, null);
        }

        try
        {
            var tokens = await _authClient.ExchangeCodeAsync(_clientId, _clientSecret, code, pending.RedirectUri);
            var user = tokens == null ? null : await _authClient.GetAuthenticatedUserAsync(_clientId, tokens.AccessToken);
            if (tokens == null || user == null)
            {
                _signInError = "Twitch did not return the account details. Please try again.";
                return (pending.OtherBrowser, null);
            }

            lock (_answersLock)
            {
                if (pending.ClientId != _clientId)
                {
                    _signInError = "The Twitch application changed during that sign-in. Please sign in again.";
                    return (pending.OtherBrowser, null);
                }
                if (pending.Account == SetupAccount.Streamer)
                {
                    if (_botLogin != null && _botLogin == _streamerLogin && _botLogin != user.Login) _botLogin = null;
                    _streamerLogin = user.Login;
                    _newStreamer = new StreamerSignIn(tokens.AccessToken, tokens.RefreshToken, user);
                }
                else
                {
                    _botLogin = user.Login;
                    _botChanged = true;
                }
                _signInError = null;
            }
            return (pending.OtherBrowser, user.Login);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Twitch sign-in failed during setup");
            _signInError = "Twitch rejected the sign-in. Check that the Client Secret is current, then try again.";
            return (pending.OtherBrowser, null);
        }
    }

    public void UseStreamerAsBot()
    {
        lock (_answersLock)
        {
            if (_streamerLogin == null) throw new SetupException("Sign in with your streamer account first.");
            _botLogin = _streamerLogin;
            _botChanged = true;
        }
    }

    public static async Task<string> TestPostgresAsync(string? connectionString)
    {
        var builder = ParsePostgres(connectionString);
        builder.Timeout = 5;
        builder.Pooling = false;

        try
        {
            await using var connection = new NpgsqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            return "Connected.";
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            return $"Connected. The database '{builder.Database}' does not exist yet. The bot creates it when it starts, if this login is allowed to create databases.";
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            throw new SetupException($"Could not connect: {ex.Message}");
        }
    }

    /// <returns>The saved streamer, or null unless they signed in during this run; saved settings alone don't prove who is here.</returns>
    public async Task<TwitchAuthenticatedUser?> CompleteAsync(CompleteRequest request)
    {
        await _finishLock.WaitAsync();
        try
        {
            ThrowIfFinished();
            Dictionary<string, object?> changes;
            StreamerSignIn? streamer;
            string clientId, clientSecret;
            bool botChanged;
            lock (_answersLock)
            {
                (clientId, clientSecret, streamer, botChanged) = (_clientId, _clientSecret, _newStreamer, _botChanged);
                changes = CollectChanges(request);
            }
            if (botChanged)
            {
                // The sign-in gave this app permission to chat as the bot account. The bot itself runs on an app token,
                // which lasts far longer and can be renewed without anyone signing in.
                changes["twitchBotAccessToken"] = await RequestAppTokenAsync(clientId, clientSecret);
                changes["twitchBotRefreshToken"] = string.Empty;
            }

            if (!File.Exists(_secretsFile)) await _settings.CreateAppSettings(changes);
            else if (changes.Count > 0) await _settings.AddOrUpdateAppSettings(changes);
            _finished = true;
            return streamer?.User;
        }
        finally
        {
            _finishLock.Release();
        }
    }

    public void Cancel()
    {
        if (!IsRerun) throw new SetupException("The bot can't start until setup is finished.");
        if (!_finishLock.Wait(0)) throw new SetupException("Your settings are being saved, so setup can't be cancelled now.");
        try
        {
            ThrowIfFinished();
            _finished = true;
        }
        finally
        {
            _finishLock.Release();
        }
    }

    private void ThrowIfFinished()
    {
        if (_finished) throw new SetupException("Setup has already finished. The bot is starting.");
    }

    private Dictionary<string, object?> CollectChanges(CompleteRequest request)
    {
        if (_clientId.Length == 0 || _clientSecret.Length == 0) throw new SetupException("Enter your Twitch application details first.");
        if (_streamerLogin == null) throw new SetupException("Sign in with your streamer account first.");
        if (_botLogin == null) throw new SetupException("Choose the account your bot will chat with first.");

        var changes = new Dictionary<string, object?>();
        AddDatabaseChanges(request, changes);

        if (_twitchAppChanged)
        {
            changes["twitchClientId"] = _clientId;
            changes["twitchClientSecret"] = _clientSecret;
        }
        if (_newStreamer != null)
        {
            changes["broadcaster"] = _streamerLogin;
            changes["twitchAccessToken"] = _newStreamer.AccessToken;
            changes["twitchRefreshToken"] = _newStreamer.RefreshToken;
        }
        if (_botChanged) changes["botName"] = _botLogin;
        if (!_hasWebAuth) changes["webauth"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return changes;
    }

    private void AddDatabaseChanges(CompleteRequest request, Dictionary<string, object?> changes)
    {
        var provider = string.IsNullOrWhiteSpace(request.Provider) ? _savedProvider : NormalizeProvider(request.Provider);
        if (_requiredProvider != null && provider != _requiredProvider)
            throw new SetupException($"The DATABASE_PROVIDER environment variable is set to '{_requiredProvider}'. Choose that database, or remove the variable and start setup again.");
        if (provider is not ("sqlite" or "postgres")) throw new SetupException("Choose SQLite or PostgreSQL.");
        if (!IsRerun || provider != _savedProvider) changes["Database:Provider"] = provider;

        if (request.SqlitePath != null)
        {
            var path = StripSqlitePrefix(request.SqlitePath.Trim());
            if (path != StripSqlitePrefix(_savedSqlite))
                changes["ConnectionStrings:SqliteConnection"] = path.Length == 0 ? string.Empty : SqlitePrefix + path;
        }

        if (provider != "postgres") return;
        var postgres = request.PostgresConnectionString?.Trim() ?? string.Empty;
        if (postgres.Length > 0)
        {
            ParsePostgres(postgres);
            changes["ConnectionStrings:PostgresConnection"] = postgres;
        }
        else if (_savedPostgres.Length == 0) throw new SetupException("Enter a PostgreSQL connection string.");
    }

    private static NpgsqlConnectionStringBuilder ParsePostgres(string? connectionString)
    {
        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            throw new SetupException($"That connection string is not valid: {ex.Message}");
        }
        return string.IsNullOrWhiteSpace(builder.Host) || string.IsNullOrWhiteSpace(builder.Database)
            ? throw new SetupException("The connection string needs at least a Host and a Database.")
            : builder;
    }

    private static string NormalizeProvider(string provider) =>
        provider.Trim().ToLowerInvariant() is var name && name == "postgresql" ? "postgres" : name;

    private async Task<string> RequestAppTokenAsync(string clientId, string clientSecret)
    {
        try
        {
            return await _authClient.GetAppAccessTokenAsync(clientId, clientSecret);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new SetupException("Twitch did not accept that Client ID and Secret. Copy both again, or click New Secret to make a new one.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new SetupException("Could not reach Twitch. Check your internet connection and try again.");
        }
    }

    public static bool IsRedirectAllowed(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Host is "localhost" or "127.0.0.1");

    private static string StripSqlitePrefix(string value) =>
        value.StartsWith(SqlitePrefix, StringComparison.OrdinalIgnoreCase) ? value[SqlitePrefix.Length..] : value;

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
