using System.Security.Claims;

namespace PenguinTwitchBot.Helpers;

public static class ClaimsPrincipalExtensions
{
    public static string? GetTwitchUserId(this ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        return user.FindFirst("UserId")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }
}
