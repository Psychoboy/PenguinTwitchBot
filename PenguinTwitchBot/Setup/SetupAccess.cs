using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace PenguinTwitchBot.Setup;

/// <summary>
/// Setup runs before anyone can sign in, on a server that may listen on every interface. Only a browser on the
/// same machine gets in without the code that is printed to the console.
/// </summary>
public sealed class SetupAccess(Action<string> announceCode)
{
    public const string CookieName = "ptb_setup";
    private const int MaxFailuresPerCode = 5;
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private static readonly string[] ForwardingHeaders =
        ["Forwarded", "X-Forwarded-For", "X-Forwarded-Host", "X-Forwarded-Proto", "X-Real-IP", "Via"];

    private readonly Lock _lock = new();
    private readonly string _sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private string _code = NewCode();
    private int _failures;

    public string Code
    {
        get { lock (_lock) return _code; }
    }

    public string SessionToken => _sessionToken;

    /// <summary>Must run before forwarded headers are applied, because that rewrites the remote address.</summary>
    public bool IsAllowed(HttpContext context) =>
        IsSameMachine(context) || FixedTimeEquals(context.Request.Cookies[CookieName], _sessionToken);

    public bool TryUnlock(string? code)
    {
        string? replacement = null;
        lock (_lock)
        {
            if (FixedTimeEquals(code?.Trim().ToUpperInvariant(), _code)) return true;
            if (++_failures >= MaxFailuresPerCode)
            {
                _failures = 0;
                replacement = _code = NewCode();
            }
        }
        if (replacement != null) announceCode(replacement);
        return false;
    }

    private static bool IsSameMachine(HttpContext context)
    {
        if (context.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address)) return false;
        if (ForwardingHeaders.Any(context.Request.Headers.ContainsKey)) return false;
        // A hostile website can point its own domain at 127.0.0.1, so the name in the address bar matters too.
        return IsLocalHostName(context.Request.Host.Host);
    }

    public static bool IsLocalHostName(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));

    private static bool FixedTimeEquals(string? actual, string expected) =>
        actual != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected));

    private static string NewCode() => RandomNumberGenerator.GetString(CodeAlphabet, 8);
}
