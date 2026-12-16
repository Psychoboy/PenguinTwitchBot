namespace PenguinTwitchBot.Setup;

public enum SetupOutcome { Completed, Cancelled, Stopped }

public enum SetupAccount { Streamer, Bot }

public sealed record SetupDatabaseState(string Provider, string SqlitePath, bool HasPostgresConnection);

public sealed record SetupState(
    bool Authorized,
    bool IsRerun = false,
    string RedirectUri = "",
    bool RedirectUriAllowed = true,
    string ClientId = "",
    bool HasClientSecret = false,
    string? StreamerLogin = null,
    string? BotLogin = null,
    string? SignInError = null,
    SetupDatabaseState? Database = null);

public sealed record UnlockRequest(string? Code);
public sealed record TwitchAppRequest(string? ClientId, string? ClientSecret);
public sealed record AuthorizeRequest(SetupAccount Account, bool OtherBrowser);
public sealed record AuthorizeResponse(string Url);
public sealed record TestDatabaseRequest(string? ConnectionString);
public sealed record CompleteRequest(string? Provider, string? SqlitePath, string? PostgresConnectionString);

public sealed class SetupException(string message) : Exception(message);
