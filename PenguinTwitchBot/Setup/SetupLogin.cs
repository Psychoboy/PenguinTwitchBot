using System.Security.Cryptography;
using System.Text;
using PenguinTwitchBot.TwitchApi.Auth;

namespace PenguinTwitchBot.Setup;

/// <summary>
/// Carries the streamer who signed in during setup over to the bot that starts afterwards in the same process, so
/// they don't have to sign in again. Works once, and only for the browser holding the ticket cookie.
/// </summary>
public sealed class SetupLogin(TimeProvider? timeProvider = null)
{
    public const string CookieName = "ptb_setup_login";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private sealed record Ticket(string Token, TwitchAuthenticatedUser User, DateTimeOffset Expires);

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private Ticket? _ticket;

    public string Issue(TwitchAuthenticatedUser user)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        Volatile.Write(ref _ticket, new Ticket(token, user, _time.GetUtcNow().Add(Lifetime)));
        return token;
    }

    public TwitchAuthenticatedUser? Redeem(string? token)
    {
        var ticket = Volatile.Read(ref _ticket);
        if (ticket == null || string.IsNullOrEmpty(token) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(ticket.Token)))
        {
            return null;
        }
        if (Interlocked.CompareExchange(ref _ticket, null, ticket) != ticket) return null;
        return ticket.Expires > _time.GetUtcNow() ? ticket.User : null;
    }
}
