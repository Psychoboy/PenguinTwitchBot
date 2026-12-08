using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Points;

namespace PenguinTwitchBot.Controllers;

public partial class TwitchExtensionController
{
    #region Commands Lookup

    private static readonly HashSet<string> OffsiteCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "social", "socials", "links", "link", "offsite",
        "donate", "donation", "donations", "tip", "tips",
        "merch", "merchandise", "sponsor", "sponsors",
        "affiliate", "affiliates", "promo", "promotion", "promotions",
        "discord", "youtube", "twitter", "instagram", "tiktok",
        "website", "patreon", "kofi"
    };

    private static readonly HashSet<string> OffsiteCommandNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "discord", "disc", "youtube", "yt", "twitter", "x",
        "instagram", "insta", "ig", "tiktok", "tt", "facebook", "fb",
        "reddit", "bluesky", "bsky", "threads", "mastodon", "snapchat",
        "pinterest", "linkedin", "tumblr",
        "merch", "merchandise", "merchstore",
        "donate", "donation", "donations", "tip", "tips",
        "patreon", "kofi", "ko-fi", "paypal", "venmo", "cashapp",
        "wishlist", "throne", "streamlabs", "streamelements",
        "website", "web", "site", "blog", "podcast",
        "socials", "social", "links", "linktree", "linktr", "carrd", "beacons",
        "github", "gitlab", "steam", "epic",
        "sponsor", "sponsors", "affiliate", "promo", "gofundme", "humble",
        "kick", "rumble", "vimeo", "soundcloud", "bandcamp", "applemusic"
    };

    private static readonly Regex CompleteUrlRegex = new(
        @"(?:https?://|www\.)[^\s<>()\[\]""'`,;]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BareOffsiteDomainRegex = new(
        @"\b(?:discord\.gg|discord\.com|youtu\.be|youtube\.com|twitter\.com|x\.com|instagram\.com|tiktok\.com|linktr\.ee|ko-fi\.com|patreon\.com|bit\.ly|tinyurl\.com|streamlabs\.com|streamelements\.com|throne\.com|github\.com|gitlab\.com|reddit\.com|bsky\.app|facebook\.com|fb\.gg|paypal\.me|venmo\.com|cash\.app|gofundme\.com|carrd\.co|beacons\.ai|soundcloud\.com|bandcamp\.com|kick\.com|rumble\.com|steampowered\.com|steamcommunity\.com)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex OffsiteDescriptionCtaRegex = new(
        @"\b(join (?:our|the|my) discord|discord server|youtube channel|follow (?:me |us )?on (?:twitter|x|instagram|tiktok|bluesky)|merch store|buy merch|tip jar|linktree|visit (?:our|the|my) website|check out (?:our|the|my) website|offsite|external link|sponsor link|affiliate link|throne wishlist)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CategoryTokenSplitRegex = new(
        @"[^a-z0-9]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [HttpGet("commands")]
    public async Task<IActionResult> GetCommands([FromQuery] string? category = null, [FromQuery] string? search = null)
    {
        var offsiteTargets = await GetOffsiteActionCommandTargetsAsync();

        var allCommands = new List<ExtensionCommandResponse>();
        await AppendDefaultCommandsAsync(allCommands, offsiteTargets);
        await AppendPointCommandsAsync(allCommands);
        if (!offsiteTargets.InspectionFailed)
        {
            await AppendActionCommandsAsync(allCommands, offsiteTargets);
        }

        await AppendExternalCommandsAsync(allCommands);

        var distinct = allCommands
            .Where(c => !IsOffsiteCommand(c.Command, c.Category, c.Description))
            .DistinctBy(c => c.Command, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "all", StringComparison.OrdinalIgnoreCase))
        {
            distinct = distinct.Where(c => string.Equals(c.Category, category, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            distinct = distinct.Where(c =>
                c.Command.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                c.Description.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                c.Category.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                (c.Rank != null && c.Rank.Contains(s, StringComparison.OrdinalIgnoreCase)));
        }

        return Ok(distinct.OrderBy(c => c.Command).ToList());
    }

    private sealed record OffsiteActionCommandTargets(
        HashSet<Guid> ActionCommandIds,
        HashSet<Guid> DefaultCommandIds,
        HashSet<string> CommandNames,
        bool InspectionFailed = false);

    private async Task<OffsiteActionCommandTargets> GetOffsiteActionCommandTargetsAsync()
    {
        var actionCommandIds = new HashSet<Guid>();
        var defaultCommandIds = new HashSet<Guid>();
        var commandNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (_actionManagementService == null)
        {
            return new OffsiteActionCommandTargets(actionCommandIds, defaultCommandIds, commandNames);
        }

        try
        {
            var actions = await _actionManagementService.GetAllActionsAsync();
            var actionsById = actions
                .Where(a => a.Id != Guid.Empty)
                .GroupBy(a => a.Id)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var action in actions)
            {
                if (!action.Enabled)
                {
                    continue;
                }

                var visited = new HashSet<Guid>();
                if (!ActionContainsOffsiteLink(action, actionsById, visited))
                {
                    continue;
                }

                foreach (var trigger in action.Triggers.Where(t => t.Enabled))
                {
                    if (trigger.CommandId.HasValue)
                    {
                        actionCommandIds.Add(trigger.CommandId.Value);
                    }

                    if (trigger.DefaultCommandId.HasValue)
                    {
                        defaultCommandIds.Add(trigger.DefaultCommandId.Value);
                    }

                    if ((trigger.Type == TriggerTypes.Command || trigger.Type == TriggerTypes.DefaultCommand) &&
                        !string.IsNullOrWhiteSpace(trigger.Name))
                    {
                        commandNames.Add(trigger.Name.Trim().TrimStart('!', '/', '#'));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to inspect action sub-actions for offsite links; omitting action-backed commands");
            return new OffsiteActionCommandTargets(actionCommandIds, defaultCommandIds, commandNames, InspectionFailed: true);
        }

        return new OffsiteActionCommandTargets(actionCommandIds, defaultCommandIds, commandNames);
    }

    private static bool ActionContainsOffsiteLink(
        ActionType action,
        Dictionary<Guid, ActionType> actionsById,
        HashSet<Guid> visitedActionIds)
    {
        if (action.Id != Guid.Empty && !visitedActionIds.Add(action.Id))
        {
            return false;
        }

        return SubActionsContainOffsiteLink(action.SubActions, actionsById, visitedActionIds) ||
               SubActionsContainOffsiteLink(action.CatchSubActions, actionsById, visitedActionIds);
    }

    private static bool SubActionsContainOffsiteLink(
        IEnumerable<SubActionType>? subActions,
        Dictionary<Guid, ActionType> actionsById,
        HashSet<Guid> visitedActionIds)
    {
        if (subActions == null)
        {
            return false;
        }

        foreach (var subAction in subActions)
        {
            if (!subAction.Enabled)
            {
                continue;
            }

            if (ViewerFacingSubActionContainsOffsiteLink(subAction))
            {
                return true;
            }

            if (subAction is LogicIfElseType ifElse &&
                (SubActionsContainOffsiteLink(ifElse.TrueSubActions, actionsById, visitedActionIds) ||
                 SubActionsContainOffsiteLink(ifElse.FalseSubActions, actionsById, visitedActionIds)))
            {
                return true;
            }

            if (subAction is ExecuteActionType executeAction &&
                executeAction.ActionId.HasValue &&
                actionsById.TryGetValue(executeAction.ActionId.Value, out var childAction) &&
                childAction.Enabled &&
                ActionContainsOffsiteLink(childAction, actionsById, visitedActionIds))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ViewerFacingSubActionContainsOffsiteLink(SubActionType subAction)
    {
        return subAction switch
        {
            ChatType chat => ContainsOffsiteLink(chat.Text),
            AlertType alert => ContainsOffsiteLink(alert.Text),
            TtsType tts => ContainsOffsiteLink(tts.Text),
            ObsSetTextType obsText => ContainsOffsiteLink(obsText.TextContent),
            _ => false
        };
    }

    internal static bool ContainsOffsiteLink(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var hasOffsiteUrl = false;
        var textWithoutUrls = CompleteUrlRegex.Replace(text, match =>
        {
            var candidate = match.Value.TrimEnd('.', ',', '!', '?', ':', ';');
            var normalized = candidate.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                ? "https://" + candidate
                : candidate;

            if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
                string.IsNullOrWhiteSpace(uri.Host) ||
                !IsTwitchOrAmazonHost(uri.Host))
            {
                hasOffsiteUrl = true;
            }

            return " ";
        });

        if (hasOffsiteUrl)
        {
            return true;
        }

        return BareOffsiteDomainRegex.IsMatch(textWithoutUrls);
    }

    private static bool IsTwitchOrAmazonHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        var normalized = host.Trim().TrimEnd('.');
        return normalized.Equals("twitch.tv", StringComparison.OrdinalIgnoreCase) ||
               normalized.EndsWith(".twitch.tv", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("amazon.com", StringComparison.OrdinalIgnoreCase) ||
               normalized.EndsWith(".amazon.com", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("amzn.to", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("amzn.com", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsOffsiteCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return false;
        }

        var tokens = CategoryTokenSplitRegex.Split(category.Trim());
        return tokens.Any(t => t.Length > 0 && OffsiteCategories.Contains(t));
    }

    internal static bool IsOffsiteCommand(string? commandName, string? category, string? description)
    {
        if (IsOffsiteCategory(category))
        {
            return true;
        }

        var normalizedName = (commandName ?? string.Empty).Trim().TrimStart('!', '/', '#');
        if (normalizedName.Length > 0 && OffsiteCommandNames.Contains(normalizedName))
        {
            return true;
        }

        if (ContainsOffsiteLink(description))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(description) && OffsiteDescriptionCtaRegex.IsMatch(description))
        {
            return true;
        }

        return false;
    }

    private async Task AppendDefaultCommandsAsync(
        List<ExtensionCommandResponse> allCommands,
        OffsiteActionCommandTargets offsiteTargets)
    {
        var defaultCommands = await _commandHandler.GetDefaultCommandsFromDb();
        foreach (var cmd in defaultCommands.Where(x => !x.Disabled && !x.ExcludeFromUi && x.MinimumRank < Rank.Moderator))
        {
            if (offsiteTargets.DefaultCommandIds.Contains(cmd.Id) ||
                offsiteTargets.CommandNames.Contains(cmd.CustomCommandName))
            {
                continue;
            }

            allCommands.Add(new ExtensionCommandResponse(
                Command: "!" + cmd.CustomCommandName,
                Category: string.IsNullOrWhiteSpace(cmd.Category) ? (string.IsNullOrWhiteSpace(cmd.ModuleName) ? "General" : cmd.ModuleName) : cmd.Category,
                Description: cmd.Description ?? string.Empty,
                Cost: cmd.Cost,
                UserCooldown: cmd.UserCooldown,
                GlobalCooldown: cmd.GlobalCooldown,
                Rank: cmd.MinimumRank.ToString()));
        }
    }

    private async Task AppendPointCommandsAsync(List<ExtensionCommandResponse> allCommands)
    {
        var pointTypes = await _pointsSystem.GetPointTypes();
        foreach (var pt in pointTypes)
        {
            foreach (var cmd in pt.PointCommands.Where(x => !x.Disabled && !x.ExcludeFromUi && x.MinimumRank < Rank.Moderator))
            {
                var desc = cmd.CommandType == Database.Bot.Models.Points.PointCommandType.Get
                    ? $"Checks your {pt.Name} balance."
                    : string.Empty;

                allCommands.Add(new ExtensionCommandResponse(
                    Command: "!" + cmd.CommandName,
                    Category: pt.Name,
                    Description: desc,
                    Cost: cmd.Cost,
                    UserCooldown: cmd.UserCooldown,
                    GlobalCooldown: cmd.GlobalCooldown,
                    Rank: cmd.MinimumRank.ToString()));
            }
        }
    }

    private async Task AppendActionCommandsAsync(
        List<ExtensionCommandResponse> allCommands,
        OffsiteActionCommandTargets offsiteTargets)
    {
        if (offsiteTargets.InspectionFailed)
        {
            return;
        }

        var actionCommands = await _actionCommandService.GetAllAsync();
        foreach (var cmd in actionCommands.Where(x => !x.Disabled && !x.ExcludeFromUi && x.MinimumRank < Rank.Moderator))
        {
            if (offsiteTargets.ActionCommandIds.Contains(cmd.Id) ||
                offsiteTargets.CommandNames.Contains(cmd.CommandName))
            {
                continue;
            }

            allCommands.Add(new ExtensionCommandResponse(
                Command: "!" + cmd.CommandName,
                Category: string.IsNullOrWhiteSpace(cmd.Category) ? "Actions" : cmd.Category,
                Description: cmd.Description ?? string.Empty,
                Cost: cmd.Cost,
                UserCooldown: cmd.UserCooldown,
                GlobalCooldown: cmd.GlobalCooldown,
                Rank: cmd.MinimumRank.ToString()));
        }
    }

    private async Task AppendExternalCommandsAsync(List<ExtensionCommandResponse> allCommands)
    {
        var externalCommands = await _commandHandler.GetExternalCommands();
        foreach (var cmd in externalCommands.Where(x => !x.Disabled && !x.ExcludeFromUi && x.MinimumRank < Rank.Moderator))
        {
            allCommands.Add(new ExtensionCommandResponse(
                Command: "!" + cmd.CommandName,
                Category: string.IsNullOrWhiteSpace(cmd.Category) ? "Custom" : cmd.Category,
                Description: cmd.Description ?? string.Empty,
                Cost: cmd.Cost,
                UserCooldown: cmd.UserCooldown,
                GlobalCooldown: cmd.GlobalCooldown,
                Rank: cmd.MinimumRank.ToString()));
        }
    }

    [HttpGet("commands/categories")]
    public async Task<IActionResult> GetCommandCategories()
    {
        var commandsResult = await GetCommands();
        if (commandsResult is OkObjectResult ok && ok.Value is List<ExtensionCommandResponse> list)
        {
            var categories = list
                .Select(c => c.Category)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            return Ok(categories);
        }

        return Ok(new List<string>());
    }

    #endregion
}
