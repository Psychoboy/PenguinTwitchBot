using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/commands")]
[Produces("application/json")]
public sealed partial class CommandsController(
    ICommandHandler commandHandler,
    IAlias aliasService,
    IPointsSystem pointsSystem,
    IActionCommandService actionCommandService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    private const int MaxPageSize = 200;

    [GeneratedRegex("([A-Z])", RegexOptions.Compiled)]
    private static partial Regex PascalCaseSplitRegex();

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ViewerCommandsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ViewerCommandsResponseDto>> GetCommands(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] bool includeAliases = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var tempCommands = new List<InternalCommandRow>();

        var defaultCommands = await commandHandler.GetDefaultCommandsFromDb();
        foreach (var command in defaultCommands.Where(x => !x.Disabled && !x.ExcludeFromUi))
        {
            var splitModule = SplitModuleName(command.ModuleName);
            tempCommands.Add(new InternalCommandRow(
                Command: "!" + command.CustomCommandName,
                UserCooldown: command.UserCooldown,
                GlobalCooldown: command.GlobalCooldown,
                Rank: command.MinimumRank,
                Cost: command.Cost,
                Description: string.IsNullOrWhiteSpace(command.Description) ? splitModule : command.Description,
                Category: string.IsNullOrWhiteSpace(command.Category) ? splitModule : command.Category,
                IsAlias: false,
                SpecificUser: command.SpecificUserOnly,
                SpecificUsers: command.SpecificUsersOnly));
        }

        var pointTypes = await pointsSystem.GetPointTypes();
        foreach (var pointType in pointTypes)
        {
            var pointName = pointType.Name;
            foreach (var command in pointType.PointCommands.Where(x => !x.Disabled && !x.ExcludeFromUi))
            {
                var description = command.CommandType switch
                {
                    PointCommandType.Set => $"Sets {pointName} to a specific amount for a viewer.",
                    PointCommandType.Add => $"Adds a specific amount of {pointName} for a viewer.",
                    PointCommandType.Remove => $"Removes a specific amount of {pointName} from a viewer.",
                    PointCommandType.Get => $"Checks your {pointName} balance.",
                    PointCommandType.AddActive => $"Adds a specific amount of {pointName} to all active viewers.",
                    _ => string.Empty
                };

                tempCommands.Add(new InternalCommandRow(
                    Command: "!" + command.CommandName,
                    UserCooldown: command.UserCooldown,
                    GlobalCooldown: command.GlobalCooldown,
                    Rank: command.MinimumRank,
                    Cost: command.Cost,
                    Description: description,
                    Category: pointName,
                    IsAlias: false,
                    SpecificUser: command.SpecificUserOnly,
                    SpecificUsers: command.SpecificUsersOnly));
            }
        }

        var externalCommands = await commandHandler.GetExternalCommands();
        foreach (var command in externalCommands.Where(x => !x.Disabled && !x.ExcludeFromUi))
        {
            tempCommands.Add(new InternalCommandRow(
                Command: "!" + command.CommandName,
                UserCooldown: command.UserCooldown,
                GlobalCooldown: command.GlobalCooldown,
                Rank: command.MinimumRank,
                Cost: command.Cost,
                Description: command.Description,
                Category: command.Category,
                IsAlias: false,
                SpecificUser: command.SpecificUserOnly,
                SpecificUsers: command.SpecificUsersOnly));
        }

        var actionCommands = await actionCommandService.GetAllAsync();
        foreach (var command in actionCommands.Where(x => !x.Disabled && !x.ExcludeFromUi))
        {
            tempCommands.Add(new InternalCommandRow(
                Command: "!" + command.CommandName,
                UserCooldown: command.UserCooldown,
                GlobalCooldown: command.GlobalCooldown,
                Rank: command.MinimumRank,
                Cost: command.Cost,
                Description: command.Description,
                Category: command.Category,
                IsAlias: false,
                SpecificUser: command.SpecificUserOnly,
                SpecificUsers: command.SpecificUsersOnly));
        }

        var aliasesEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.Alias);
        var aliases = await aliasService.GetAliasesAsync();
        foreach (var alias in aliases)
        {
            var target = tempCommands.FirstOrDefault(x => x.Command.Equals("!" + alias.CommandName, StringComparison.OrdinalIgnoreCase));
            if (target == null) continue;
            tempCommands.Add(target with
            {
                Command = "!" + alias.AliasName,
                IsAlias = true
            });
        }

        // Filter user-restricted commands
        var identityName = User.Identity?.Name;
        var filteredByUser = tempCommands.Where(x =>
            (string.IsNullOrWhiteSpace(x.SpecificUser) && x.SpecificUsers.Count == 0) ||
            (!string.IsNullOrWhiteSpace(identityName) &&
             ((x.SpecificUser != null && x.SpecificUser.Equals(identityName, StringComparison.OrdinalIgnoreCase)) ||
              x.SpecificUsers.Any(s => s.Equals(identityName, StringComparison.OrdinalIgnoreCase)))));

        var isElevated = User.Identity?.IsAuthenticated == true &&
                         (User.IsInRole("Moderator") || User.IsInRole("Streamer"));

        var visibleCommands = (isElevated
                ? filteredByUser
                : filteredByUser.Where(x => x.Rank < Rank.Moderator))
            .OrderBy(x => x.Command, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(x => x.Command, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var categories = visibleCommands
            .Select(x => x.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        IEnumerable<InternalCommandRow> query = visibleCommands;
        if (!includeAliases || !aliasesEnabled)
        {
            query = query.Where(x => !x.IsAlias);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(x => x.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Command.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Rank.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var matchedList = query.ToList();
        var totalCount = matchedList.Count;
        var pagedItems = matchedList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ViewerCommandDto(
                Command: x.Command,
                Category: x.Category,
                Description: x.Description,
                Rank: x.Rank.ToString(),
                Cost: x.Cost,
                UserCooldown: x.UserCooldown,
                GlobalCooldown: x.GlobalCooldown,
                IsAlias: x.IsAlias))
            .ToList();

        return Ok(new ViewerCommandsResponseDto(
            Items: pagedItems,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            Categories: categories,
            AliasesEnabled: aliasesEnabled));
    }

    private static string SplitModuleName(string moduleName) =>
        PascalCaseSplitRegex().Replace(moduleName ?? string.Empty, " $1").Trim();

    private sealed record InternalCommandRow(
        string Command,
        int UserCooldown,
        int GlobalCooldown,
        Rank Rank,
        int Cost,
        string Description,
        string Category,
        bool IsAlias,
        string? SpecificUser,
        List<string> SpecificUsers);
}
