using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.TwitchApi.Auth;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.TwitchServices.TwitchModels;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System.Diagnostics;
using System.Security.Claims;
using System.Threading.Tasks;

namespace PenguinTwitchBot.Controllers
{
    public class HomeController(
        IConfiguration configuration,
        ILogger<HomeController> logger,
        SettingsFileManager settingsFileManager,
        IViewerFeature viewerFeature,
        IMemoryCache stateCache,
        ITwitchChatBot twitchChatBot,
        ITwitchService twitchService,
        IAuthClient authClient,
        IEmoteService? emoteService = null) : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        private string GetRequestOrigin()
        {
            var request = HttpContext?.Request;
            if (request is not null && request.Host.HasValue)
            {
                var origin = $"{request.Scheme}://{request.Host.Value}";
                if (request.PathBase.HasValue)
                {
                    origin += request.PathBase.Value;
                }

                return origin.TrimEnd('/');
            }

            return "http://localhost:5000";
        }

        public IActionResult YtPlayer()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        [HttpGet("/streamersignin")]
        [Authorize(Roles = "Streamer")]
        public IActionResult StreamerSignin()
        {
            logger.LogInformation("{ipAddress} accessed /streamersignin.", HttpContext.Connection?.RemoteIpAddress);
            var origin = GetRequestOrigin();
            var url = GetOAuthUrl($"{origin}/redirect", configuration["twitchClientId"], OAuthIntent.Streamer);
            return Redirect(url);
        }

        [HttpGet("/botsignin")]
        [Authorize(Roles = "Streamer")]
        public IActionResult BotSignin()
        {
            logger.LogInformation("{ipAddress} accessed /botsignin.", HttpContext.Connection?.RemoteIpAddress);
            var origin = GetRequestOrigin();
            var url = GetOAuthUrl($"{origin}/redirect", configuration["twitchClientId"], OAuthIntent.Bot);
            return Redirect(url);
        }

        [HttpGet("/signin")]
        public IActionResult Signin([FromQuery(Name = "r")] string? redirect)
        {
            logger.LogInformation("{ipAddress} accessed /signin.", HttpContext.Connection?.RemoteIpAddress);
            var safeRedirect = NormalizeLocalRedirect(redirect);
            var origin = GetRequestOrigin();
            var url = GetAuthorizationCodeUrl($"{origin}/redirect", safeRedirect);
            return Redirect(url);
        }



        [HttpGet("/redirect")]
        public async Task<IActionResult> OAuthRedirect(
            [FromQuery(Name = "code")] string? code,
            [FromQuery(Name = "state")] string? state,
            [FromQuery(Name = "error")] string? error)
        {
            logger.LogInformation("{ipAddress} accessed /redirect.", HttpContext.Connection?.RemoteIpAddress);

            if (!string.IsNullOrEmpty(error))
            {
                logger.LogWarning("OAuth authorization denied: {Error}", error.Replace("\r", "").Replace("\n", ""));
                return Redirect("/");
            }

            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
                return Redirect("/");

            if (!stateCache.TryGetValue(state, out OAuthStateEntry? entry) || entry is null)
                return Redirect("/");

            stateCache.Remove(state);
            var origin = GetRequestOrigin();

            return entry.Intent switch
            {
                OAuthIntent.Streamer => await HandleStreamerCallback(code, origin),
                OAuthIntent.Bot => await HandleBotCallback(code, origin),
                _ => await HandleUserCallback(code, entry.Redirect, origin)
            };
        }

        private async Task<IActionResult> HandleStreamerCallback(string code, string origin)
        {
            var resp = await authClient.ExchangeCodeAsync(
                configuration["twitchClientId"]!,
                configuration["twitchClientSecret"]!,
                code,
                $"{origin}/redirect");

            if (resp == null) return Redirect("/");

            configuration["twitchAccessToken"] = resp.AccessToken;
            configuration["twitchRefreshToken"] = resp.RefreshToken;
            twitchService.SetAccessToken(resp.AccessToken);

            await settingsFileManager.AddOrUpdateAppSetting("twitchAccessToken", resp.AccessToken);
            await settingsFileManager.AddOrUpdateAppSetting("twitchRefreshToken", resp.RefreshToken);

            await twitchService.ValidateAndRefreshToken();

            return Redirect("/settings/bot-auth");
        }

        private async Task<IActionResult> HandleBotCallback(string code, string origin)
        {
            var resp = await authClient.ExchangeCodeAsync(
                configuration["twitchClientId"]!,
                configuration["twitchClientSecret"]!,
                code,
                $"{origin}/redirect");

            if (resp == null) return Redirect("/");

            configuration["twitchBotAccessToken"] = resp.AccessToken;
            configuration["twitchBotRefreshToken"] = resp.RefreshToken;
            twitchChatBot.SetAccessToken(resp.AccessToken);

            await settingsFileManager.AddOrUpdateAppSetting("twitchBotAccessToken", resp.AccessToken);
            await settingsFileManager.AddOrUpdateAppSetting("twitchBotRefreshToken", resp.RefreshToken);

            return Redirect("/settings/bot-auth");
        }

        private async Task<IActionResult> HandleUserCallback(string code, string? redirect, string origin)
        {
            var resp = await authClient.ExchangeCodeAsync(
                configuration["twitchClientId"]!,
                configuration["twitchClientSecret"]!,
                code,
                $"{origin}/redirect");

            if (resp == null) return Redirect("/");

            var broadcaster = configuration["broadcaster"];
            if (broadcaster == null)
            {
                logger.LogError("Broadcaster is not set.");
                return Redirect("/");
            }

            var botName = configuration["botName"];
            if (botName == null)
            {
                logger.LogError("Botname is not set.");
                return Redirect("/");
            }

            var user = await authClient.GetAuthenticatedUserAsync(configuration["twitchClientId"]!, resp.AccessToken);
            if (user != null)
            {
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, user.Login),
                    new Claim(ClaimTypes.Role, broadcaster.Equals(user.Login, StringComparison.OrdinalIgnoreCase) || botName.Equals(user.Login, StringComparison.OrdinalIgnoreCase) ? "Streamer" : "Viewer"),
                    new Claim("ProfilePicture", user.ProfileImageUrl),
                    new Claim("DisplayName", user.DisplayName),
                    new Claim("UserId", user.Id),
                    new Claim(ClaimTypes.NameIdentifier, user.Id),
                    new Claim("SessionIssued", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString())
                };

                if (await viewerFeature.IsFollowerByUsername(user.Login))
                {
                    claims.Add(new Claim(ClaimTypes.Role, "Follower"));
                }

                var viewer = await viewerFeature.GetViewerByUserId(user.Id);
                if (viewer == null)
                {
                    viewer = new Viewer
                    {
                        DisplayName = user.DisplayName,
                        UserId = user.Id,
                        Username = UsernameNormalizer.Normalize(user.Login),
                        LastSeen = DateTime.UtcNow
                    };
                    await viewerFeature.SaveViewer(viewer);
                }
                else
                {
                    var updated = false;
                    var normalized = UsernameNormalizer.Normalize(user.Login);
                    if (viewer.Username != normalized)
                    {
                        viewer.Username = normalized;
                        updated = true;
                    }
                    if (viewer.DisplayName != user.DisplayName)
                    {
                        viewer.DisplayName = user.DisplayName;
                        updated = true;
                    }
                    viewer.LastSeen = DateTime.UtcNow;
                    updated = true;

                    if (updated)
                    {
                        await viewerFeature.SaveViewer(viewer);
                    }
                }

                if (viewer.isMod)
                    claims.Add(new Claim(ClaimTypes.Role, "Moderator"));

                if (viewer.isSub)
                    claims.Add(new Claim(ClaimTypes.Role, "Subscriber"));

                if (viewer.isVip)
                    claims.Add(new Claim(ClaimTypes.Role, "VIP"));

                if (viewer.isEditor)
                    claims.Add(new Claim(ClaimTypes.Role, "Editor"));

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
                };

                var authTokens = new List<AuthenticationToken>
                {
                    new() { Name = "twitch_access_token", Value = resp.AccessToken },
                    new() { Name = "twitch_expires_at", Value = DateTime.UtcNow.AddSeconds(Math.Max(60, resp.ExpiresIn - 60)).ToString("O") }
                };
                if (!string.IsNullOrWhiteSpace(resp.RefreshToken))
                {
                    authTokens.Add(new AuthenticationToken { Name = "twitch_refresh_token", Value = resp.RefreshToken });
                }
                authProperties.StoreTokens(authTokens);

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity),
                    authProperties);

                if (emoteService != null && !string.IsNullOrWhiteSpace(resp.AccessToken))
                {
                    var capturedUserId = user.Id;
                    var sessionGeneration = emoteService.InitializeViewerSession(capturedUserId, resp.AccessToken, resp.RefreshToken, resp.ExpiresIn);
                    if (sessionGeneration > 0)
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await emoteService.RefreshViewerEmotesForGenerationAsync(capturedUserId, sessionGeneration, bypassRateLimit: true);
                            }
                            catch (Exception ex)
                            {
                                logger.LogWarning(ex, "Background viewer emote sync failed after login for {UserId}", capturedUserId);
                            }
                        });
                    }
                }

                logger.LogInformation("{login} logged in to web interface", user.Login);
            }

            return LocalRedirect(NormalizeLocalRedirect(redirect));
        }

        [HttpGet("/session-ended")]
        public async Task<IActionResult> SessionEnded()
        {
            // A circuit with a revoked session may belong to a browser that has since signed in again; keep that cookie.
            if (User.Identity?.IsAuthenticated == true)
            {
                return Redirect("/");
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Redirect("/");
        }

        [HttpGet("/signout")]
        public async Task<IActionResult> Signout()
        {
            logger.LogInformation("{ipAddress} accessed /signout.", HttpContext.Connection?.RemoteIpAddress);
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                emoteService?.ClearViewerSession(userId);
            }
            // Clear the existing external cookie
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);
            return Redirect("/");
        }

        private string GetAuthorizationCodeUrl(string redirectUri, string? redirect)
        {
            var stateString = Guid.NewGuid().ToString();
            var safeRedirect = NormalizeLocalRedirect(redirect);
            stateCache.Set(stateString, new OAuthStateEntry(OAuthIntent.User, safeRedirect), DateTimeOffset.UtcNow.AddMinutes(10));
            return "https://id.twitch.tv/oauth2/authorize?" +
                   $"client_id={configuration["twitchClientId"]}&" +
                   $"redirect_uri={System.Web.HttpUtility.UrlEncode(redirectUri)}&" +
                   $"state={stateString}&" +
                   "response_type=code&" +
                   $"scope={System.Web.HttpUtility.UrlEncode("user:read:emotes")}&" + "force_verify=true";
        }

        private string NormalizeLocalRedirect(string? redirect)
        {
            if (string.IsNullOrWhiteSpace(redirect))
            {
                return "/";
            }

            var candidate = redirect.Trim();
            return Url.IsLocalUrl(candidate) ? candidate : "/";
        }

        private string GetOAuthUrl(string redirectUri, string? clientId, OAuthIntent intent)
        {
            var scopes = new List<string>()
            {
                "analytics:read:extensions",
                "user:edit",
                "user:read:email",
                "clips:edit",
                "bits:read",
                "analytics:read:games",
                "user:edit:broadcast",
                "user:read:broadcast",
                "chat:read",
                "chat:edit",
                "channel:moderate",
                "channel:read:subscriptions",
                "whispers:read",
                "whispers:edit",
                "moderation:read",
                "channel:read:redemptions",
                "channel:edit:commercial",
                "channel:read:hype_train",
                "channel:read:stream_key",
                "channel:manage:extensions",
                "channel:manage:broadcast",
                "user:edit:follows",
                "channel:manage:redemptions",
                "channel:read:editors",
                "channel:manage:videos",
                "user:read:blocked_users",
                "user:manage:blocked_users",
                "user:read:subscriptions",
                "user:read:follows",
                "channel:manage:polls",
                "channel:manage:predictions",
                "channel:read:polls",
                "channel:read:predictions",
                "moderator:manage:automod",
                "channel:manage:schedule",
                "channel:read:goals",
                "moderator:read:automod_settings",
                "moderator:manage:automod_settings",
                "moderator:manage:banned_users",
                "moderator:read:blocked_terms",
                "moderator:manage:blocked_terms",
                "moderator:read:chat_settings",
                "moderator:manage:chat_settings",
                "channel:manage:raids",
                "moderator:manage:announcements",
                "moderator:manage:chat_messages",
                "user:manage:chat_color",
                "channel:manage:moderators",
                "channel:read:vips",
                "channel:manage:vips",
                "user:manage:whispers",
                "channel:read:charity",
                "moderator:read:chatters",
                "moderator:read:shield_mode",
                "moderator:manage:shield_mode",
                "moderator:read:shoutouts",
                "moderator:manage:shoutouts",
                "moderator:read:followers",
                "channel:read:guest_star",
                "channel:manage:guest_star",
                "moderator:read:guest_star",
                "moderator:manage:guest_star",
                "channel:bot",
                "user:bot",
                "user:read:chat",
                "channel:manage:ads",
                "channel:read:ads",
                "user:write:chat",
                "moderator:read:suspicious_users"
            };
            var scopeStr = string.Join("+", scopes);
            var stateString = Guid.NewGuid().ToString();
            stateCache.Set(stateString, new OAuthStateEntry(intent), DateTimeOffset.UtcNow.AddMinutes(10));
            return "https://id.twitch.tv/oauth2/authorize?" +
                   $"client_id={clientId}&" +
                   $"redirect_uri={System.Web.HttpUtility.UrlEncode(redirectUri)}&" +
                   $"state={stateString}&" +
                   "response_type=code&" +
                   $"scope={scopeStr}&" + "force_verify=true";
        }

        internal enum OAuthIntent { User, Streamer, Bot }
        internal sealed record OAuthStateEntry(OAuthIntent Intent, string? Redirect = null);
    }
}
