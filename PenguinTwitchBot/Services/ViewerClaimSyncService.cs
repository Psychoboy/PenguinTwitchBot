using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Services;

public interface IViewerClaimSyncService
{
    Task<ClaimsPrincipal?> TryBuildUpdatedPrincipalAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default);
}

/// <summary>
/// Keeps authenticated viewer cookie claims (login name, display name, profile picture) in sync
/// when a viewer renames their Twitch account, without forcing a sign-out.
/// </summary>
public sealed class ViewerClaimSyncService(
    IMemoryCache memoryCache,
    IViewerFeature viewerFeature,
    ITwitchService twitchService,
    ILogger<ViewerClaimSyncService> logger) : IViewerClaimSyncService
{
    private const string DbCheckCachePrefix = "viewer_claim_db_sync_v1:";
    private const string HelixCheckCachePrefix = "viewer_claim_helix_sync_v1:";
    private static readonly TimeSpan DbCheckInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan HelixCheckInterval = TimeSpan.FromHours(12);

    private readonly KeyedSemaphore _userLocks = new(StringComparer.OrdinalIgnoreCase);

    public async Task<ClaimsPrincipal?> TryBuildUpdatedPrincipalAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
        {
            return null;
        }

        var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("UserId")?.Value;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        var key = userId.Trim();
        var dbCacheKey = $"{DbCheckCachePrefix}{key}";
        if (memoryCache.TryGetValue(dbCacheKey, out _))
        {
            return null;
        }

        try
        {
            using (await _userLocks.AcquireAsync(key, cancellationToken))
            {
                if (memoryCache.TryGetValue(dbCacheKey, out _))
                {
                    return null;
                }

                string? resolvedLogin = null;
                string? resolvedDisplayName = null;
                string? resolvedProfilePicture = null;

                var helixCacheKey = $"{HelixCheckCachePrefix}{key}";
                var shouldCheckHelix = !memoryCache.TryGetValue(helixCacheKey, out _);

                if (shouldCheckHelix)
                {
                    try
                    {
                        var twitchUser = await twitchService.GetUserById(key);
                        if (twitchUser != null)
                        {
                            if (!string.IsNullOrWhiteSpace(twitchUser.Login))
                            {
                                resolvedLogin = UsernameNormalizer.Normalize(twitchUser.Login);
                            }

                            if (!string.IsNullOrWhiteSpace(twitchUser.DisplayName))
                            {
                                resolvedDisplayName = twitchUser.DisplayName.Trim();
                            }

                            if (!string.IsNullOrWhiteSpace(twitchUser.ProfileImageUrl))
                            {
                                resolvedProfilePicture = twitchUser.ProfileImageUrl.Trim();
                            }

                            await SyncViewerRecordIfChangedAsync(key, resolvedLogin, resolvedDisplayName);
                        }

                        memoryCache.Set(helixCacheKey, true, HelixCheckInterval);
                    }
                    catch (Exception ex)
                    {
                        logger.LogDebug(ex, "Could not verify Twitch username via Helix for user {UserId}; falling back to DB record.", key);
                    }
                }

                if (string.IsNullOrWhiteSpace(resolvedLogin) || string.IsNullOrWhiteSpace(resolvedDisplayName))
                {
                    var viewer = await viewerFeature.GetViewerByUserId(key);
                    if (viewer != null)
                    {
                        if (string.IsNullOrWhiteSpace(resolvedLogin) && !string.IsNullOrWhiteSpace(viewer.Username))
                        {
                            resolvedLogin = UsernameNormalizer.Normalize(viewer.Username);
                        }

                        if (string.IsNullOrWhiteSpace(resolvedDisplayName) && !string.IsNullOrWhiteSpace(viewer.DisplayName))
                        {
                            resolvedDisplayName = viewer.DisplayName.Trim();
                        }
                    }
                }

                memoryCache.Set(dbCacheKey, true, DbCheckInterval);

                return BuildUpdatedPrincipalIfChanged(principal, identity, resolvedLogin, resolvedDisplayName, resolvedProfilePicture);
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to sync viewer identity claims for user {UserId}", key);
            return null;
        }
    }

    private async Task SyncViewerRecordIfChangedAsync(string userId, string? login, string? displayName)
    {
        if (string.IsNullOrWhiteSpace(login) && string.IsNullOrWhiteSpace(displayName))
        {
            return;
        }

        var viewer = await viewerFeature.GetViewerByUserId(userId);
        if (viewer == null)
        {
            return;
        }

        var changed = false;
        if (!string.IsNullOrWhiteSpace(login) && !string.Equals(viewer.Username, login, StringComparison.OrdinalIgnoreCase))
        {
            viewer.Username = login;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(displayName) && !string.Equals(viewer.DisplayName, displayName, StringComparison.Ordinal))
        {
            viewer.DisplayName = displayName;
            changed = true;
        }

        if (changed)
        {
            await viewerFeature.SaveViewer(viewer);
        }
    }

    private static ClaimsPrincipal? BuildUpdatedPrincipalIfChanged(
        ClaimsPrincipal original,
        ClaimsIdentity identity,
        string? resolvedLogin,
        string? resolvedDisplayName,
        string? resolvedProfilePicture)
    {
        var currentLogin = identity.FindFirst(ClaimTypes.Name)?.Value;
        var currentDisplayName = identity.FindFirst("DisplayName")?.Value;
        var currentProfilePicture = identity.FindFirst("ProfilePicture")?.Value;

        var loginChanged = !string.IsNullOrWhiteSpace(resolvedLogin) &&
            !string.Equals(currentLogin, resolvedLogin, StringComparison.OrdinalIgnoreCase);
        var displayNameChanged = !string.IsNullOrWhiteSpace(resolvedDisplayName) &&
            !string.Equals(currentDisplayName, resolvedDisplayName, StringComparison.Ordinal);
        var profilePictureChanged = !string.IsNullOrWhiteSpace(resolvedProfilePicture) &&
            !string.Equals(currentProfilePicture, resolvedProfilePicture, StringComparison.Ordinal);

        if (!loginChanged && !displayNameChanged && !profilePictureChanged)
        {
            return null;
        }

        var updatedClaims = new List<Claim>();
        foreach (var claim in identity.Claims)
        {
            if (loginChanged && claim.Type == ClaimTypes.Name) continue;
            if (displayNameChanged && claim.Type == "DisplayName") continue;
            if (profilePictureChanged && claim.Type == "ProfilePicture") continue;
            updatedClaims.Add(claim);
        }

        if (loginChanged)
        {
            updatedClaims.Add(new Claim(ClaimTypes.Name, resolvedLogin!));
        }

        if (displayNameChanged)
        {
            updatedClaims.Add(new Claim("DisplayName", resolvedDisplayName!));
        }

        if (profilePictureChanged)
        {
            updatedClaims.Add(new Claim("ProfilePicture", resolvedProfilePicture!));
        }

        var updatedIdentity = new ClaimsIdentity(updatedClaims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType);
        return new ClaimsPrincipal(updatedIdentity);
    }
}
