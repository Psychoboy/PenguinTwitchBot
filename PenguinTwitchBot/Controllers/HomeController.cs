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
        IEmoteService? emoteService = null,
        PenguinTwitchBot.Setup.SetupLogin? setupLogin = null) : Controller
    {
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

            var user = await authClient.GetAuthenticatedUserAsync(configuration["twitchClientId"]!, resp.AccessToken);
            var botName = configuration["botName"];
            if (user == null || (!string.IsNullOrWhiteSpace(botName) && !botName.Equals(user.Login, StringComparison.OrdinalIgnoreCase)))
            {
                logger.LogWarning("Bot sign-in used account {Login}, but the configured bot account is {BotName}", user?.Login, botName);
                return Redirect($"/settings/bot-auth?wrongBotAccount={Uri.EscapeDataString(user?.Login ?? "unknown")}");
            }

            // Signing in lets this app chat as the bot account. The app token it then uses outlives the user token.
            if (await twitchChatBot.RefreshAccessToken())
            {
                configuration["twitchBotRefreshToken"] = string.Empty;
                await settingsFileManager.AddOrUpdateAppSetting("twitchBotRefreshToken", string.Empty);
                return Redirect("/settings/bot-auth");
            }

            logger.LogWarning("Could not get an app token after bot sign-in; using the short-lived user token until the next refresh");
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

            var user = await authClient.GetAuthenticatedUserAsync(configuration["twitchClientId"]!, resp.AccessToken);
            if (user != null && !await SignInUserAsync(user, resp))
            {
                return Redirect("/");
            }

            return LocalRedirect(NormalizeLocalRedirect(redirect));
        }

        [HttpGet("/setup-login")]
        public async Task<IActionResult> SetupLogin()
        {
            var user = setupLogin?.Redeem(Request.Cookies[PenguinTwitchBot.Setup.SetupLogin.CookieName]);
            Response.Cookies.Delete(PenguinTwitchBot.Setup.SetupLogin.CookieName);

            var currentUserId = User.Identity?.IsAuthenticated == true ? User.FindFirst(ClaimTypes.NameIdentifier)?.Value : null;
            if (user == null)
            {
                return Redirect(currentUserId == null ? "/signin?r=/getting-started" : "/getting-started");
            }

            var alreadySignedIn = currentUserId == user.Id && User.IsInRole("Streamer");
            return alreadySignedIn || await SignInUserAsync(user, null) ? Redirect("/getting-started") : Redirect("/signin?r=/getting-started");
        }

        private async Task<bool> SignInUserAsync(TwitchAuthenticatedUser user, TwitchAuthTokenResponse? tokens)
        {
            var broadcaster = configuration["broadcaster"];
            if (broadcaster == null)
            {
                logger.LogError("Broadcaster is not set.");
                return false;
            }

            var botName = configuration["botName"];
            if (botName == null)
            {
                logger.LogError("Botname is not set.");
                return false;
            }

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

            if (tokens != null)
            {
                var authTokens = new List<AuthenticationToken>
                {
                    new() { Name = "twitch_access_token", Value = tokens.AccessToken },
                    new() { Name = "twitch_expires_at", Value = DateTime.UtcNow.AddSeconds(Math.Max(60, tokens.ExpiresIn - 60)).ToString("O") }
                };
                if (!string.IsNullOrWhiteSpace(tokens.RefreshToken))
                {
                    authTokens.Add(new AuthenticationToken { Name = "twitch_refresh_token", Value = tokens.RefreshToken });
                }
                authProperties.StoreTokens(authTokens);
            }

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);

            if (tokens != null && emoteService != null && !string.IsNullOrWhiteSpace(tokens.AccessToken))
            {
                var capturedUserId = user.Id;
                var sessionGeneration = emoteService.InitializeViewerSession(capturedUserId, tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn);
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
            return true;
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
            var scopeStr = string.Join("+", intent == OAuthIntent.Bot ? TwitchScopes.Bot : TwitchScopes.Streamer);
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
