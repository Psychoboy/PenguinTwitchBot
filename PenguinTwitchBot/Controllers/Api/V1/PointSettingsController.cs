using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Commands.PastyGames;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Pages.PointGameSettings;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record PointTypeCommandsDto(string Add, string Remove, string Get, string Set, string AddActive);

public sealed record PassivePointsDto(
    bool Enabled,
    int IntervalMinutes,
    long AllViewers,
    long ActiveViewers,
    long Subscribers);

public sealed record PointTypeAdminDto(
    Guid Id,
    string Name,
    string Description,
    PointTypeCommandsDto Commands,
    PassivePointsDto Passive);

public sealed record SavePointTypeRequest(string? Name, string? Description, PointTypeCommandsDto? Commands);

public sealed record MiscPointAssignmentDto(string GameName, Guid PointTypeId, string PointTypeName);

public sealed record PointTypeSelectionRequest(Guid? PointTypeId);

public sealed record MaxBetEntryDto(Guid PointTypeId, string PointTypeName, long MaxBet);

public sealed record MaxBetsDto(long MaximumAllowed, IReadOnlyList<MaxBetEntryDto> Entries);

public sealed record SaveMaxBetRequest(long? MaxBet);

public sealed record TaxPolicyDto(
    Guid PointTypeId,
    string PointTypeName,
    bool Enabled,
    int InactiveDays,
    long MinimumBalance,
    decimal Percentage,
    long MaximumDeduction);

public sealed record SaveTaxPolicyRequest(
    bool Enabled,
    int InactiveDays,
    long MinimumBalance,
    decimal Percentage,
    long MaximumDeduction);

public sealed record TopPointTypeDto(Guid PointTypeId);

[ApiController]
[Route("api/v1/admin/point-settings")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class PointSettingsController(
    IPointsSystem pointsSystem,
    IGameSettingsService gameSettingsService,
    ICommandHelper commandHelper) : ControllerBase
{
    public const int MaxNameLength = 50;
    public const int MaxDescriptionLength = 250;
    public const int MaxCommandLength = 50;
    public const int MinPassiveInterval = 1;
    public const long MaxSafeAmount = 9007199254740991;
    public const int MaxPassiveInterval = 1440;
    public const int MaxInactiveDays = 3650;

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    private static readonly PointCommandType[] CommandTypes =
    [
        PointCommandType.Add,
        PointCommandType.Remove,
        PointCommandType.Get,
        PointCommandType.Set,
        PointCommandType.AddActive
    ];

    [HttpGet("point-types")]
    [ProducesResponseType(typeof(IReadOnlyList<PointTypeAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PointTypeAdminDto>>> GetPointTypes() =>
        Ok((await GetOrderedPointTypesAsync()).Select(ToDto).ToList());

    [HttpPost("point-types")]
    [ProducesResponseType(typeof(PointTypeAdminDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PointTypeAdminDto>> CreatePointType([FromBody] SavePointTypeRequest? request)
    {
        await WriteLock.WaitAsync();
        try
        {
            var existing = (await pointsSystem.GetPointTypes()).ToList();
            var (normalized, error) = await NormalizeAsync(request, existing, null);
            if (error is not null) return BadRequestProblem(error);

            var pointType = new PointType
            {
                Id = Guid.CreateVersion7(),
                Name = normalized!.Name,
                Description = normalized.Description,
            };
            foreach (var type in CommandTypes)
            {
                pointType.PointCommands.Add(new PointCommand
                {
                    CommandName = normalized.Commands[type],
                    CommandType = type,
                    MinimumRank = type == PointCommandType.Get ? Rank.Viewer : Rank.Streamer,
                    SayCooldown = false,
                    Category = "Points",
                });
            }
            await pointsSystem.AddPointType(pointType);
            return StatusCode(StatusCodes.Status201Created, ToDto(pointType));
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpPut("point-types/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdatePointType(Guid id, [FromBody] SavePointTypeRequest? request)
    {
        await WriteLock.WaitAsync();
        try
        {
            var existing = (await pointsSystem.GetPointTypes()).ToList();
            var pointType = existing.FirstOrDefault(p => p.Id == id);
            if (pointType is null) return NotFoundProblem();

            var (normalized, error) = await NormalizeAsync(request, existing, pointType);
            if (error is not null) return BadRequestProblem(error);

            pointType.Name = normalized!.Name;
            pointType.Description = normalized.Description;
            foreach (var type in CommandTypes)
            {
                var command = pointType.PointCommands.FirstOrDefault(c => c.CommandType == type);
                if (command is null)
                {
                    pointType.PointCommands.Add(new PointCommand
                    {
                        Id = Guid.CreateVersion7(),
                        PointTypeId = pointType.Id,
                        CommandName = normalized.Commands[type],
                        CommandType = type,
                        MinimumRank = type == PointCommandType.Get ? Rank.Viewer : Rank.Streamer,
                        SayCooldown = false,
                        Category = "Points",
                    });
                }
                else
                {
                    command.CommandName = normalized.Commands[type];
                }
            }
            await pointsSystem.UpdatePointType(pointType);
            return NoContent();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpDelete("point-types/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeletePointType(Guid id)
    {
        await WriteLock.WaitAsync();
        try
        {
            var existing = (await pointsSystem.GetPointTypes()).ToList();
            if (existing.All(p => p.Id != id)) return NotFoundProblem();
            if (existing.Count <= 1)
            {
                return Problem(
                    title: "Point type required",
                    detail: "At least one point type must remain. Rename or repurpose this one instead.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            var games = (await gameSettingsService.GetAllPointTypes() ?? [])
                .Where(p => p.PointType.Id == id)
                .Select(p => p.Setting.GameName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (games.Count > 0)
            {
                return Problem(
                    title: "Point type in use",
                    detail: $"This point type is used by: {string.Join(", ", games)}. Assign those games another point type first.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            await pointsSystem.DeletePointType(id);
            return NoContent();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpPut("point-types/{id:guid}/passive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SavePassive(Guid id, [FromBody] PassivePointsDto? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (request.IntervalMinutes is < MinPassiveInterval or > MaxPassiveInterval)
        {
            return BadRequestProblem($"Payout interval must be between {MinPassiveInterval} and {MaxPassiveInterval} minutes.");
        }
        if (request.AllViewers < 0 || request.ActiveViewers < 0 || request.Subscribers < 0)
        {
            return BadRequestProblem("Passive point amounts cannot be negative.");
        }
        if (request.AllViewers > MaxSafeAmount || request.ActiveViewers > MaxSafeAmount || request.Subscribers > MaxSafeAmount)
        {
            return BadRequestProblem($"Passive point amounts cannot exceed {MaxSafeAmount}.");
        }

        await WriteLock.WaitAsync();
        try
        {
            var pointType = await pointsSystem.GetPointTypeById(id);
            if (pointType is null) return NotFoundProblem();

            pointType.PassivePointsEnabled = request.Enabled;
            pointType.PassivePointsIntervalMinutes = request.IntervalMinutes;
            pointType.PassivePointsAllViewers = request.AllViewers;
            pointType.PassivePointsActiveViewers = request.ActiveViewers;
            pointType.PassivePointsSubscribers = request.Subscribers;
            await pointsSystem.UpdatePointType(pointType);
            return NoContent();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    [HttpGet("misc-assignments")]
    [ProducesResponseType(typeof(IReadOnlyList<MiscPointAssignmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MiscPointAssignmentDto>>> GetMiscAssignments() =>
        Ok((await LoadMiscAssignmentsAsync())
            .Select(a => new MiscPointAssignmentDto(a.Assignment.Setting.GameName, a.Assignment.PointType.Id, a.Assignment.PointType.Name))
            .ToList());

    [HttpPut("misc-assignments/{gameName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveMiscAssignment(string gameName, [FromBody] PointTypeSelectionRequest? request)
    {
        if (request?.PointTypeId is not { } pointTypeId || pointTypeId == Guid.Empty) return BadRequestProblem("Select a point type.");

        var assignment = (await LoadMiscAssignmentsAsync())
            .FirstOrDefault(a => string.Equals(a.Assignment.Setting.GameName, gameName, StringComparison.OrdinalIgnoreCase));
        if (assignment is null)
        {
            return Problem(title: "Not found", detail: "That point assignment does not exist.", statusCode: StatusCodes.Status404NotFound);
        }
        if (await pointsSystem.GetPointTypeById(pointTypeId) is null) return BadRequestProblem("The selected point type no longer exists.");

        await WriteLock.WaitAsync();
        try
        {
            await pointsSystem.SetPointTypeForGame(assignment.Assignment.Setting.GameName, pointTypeId);
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    [HttpGet("max-bets")]
    [ProducesResponseType(typeof(MaxBetsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MaxBetsDto>> GetMaxBets()
    {
        var entries = new List<MaxBetEntryDto>();
        foreach (var pointType in await GetOrderedPointTypesAsync())
        {
            var maxBet = await MaxBetSettings.GetForPointTypeAsync(gameSettingsService, pointType.Id);
            entries.Add(new MaxBetEntryDto(pointType.Id, pointType.Name, maxBet));
        }
        return Ok(new MaxBetsDto(MaxBetSettings.MaximumAllowedBet, entries));
    }

    [HttpPut("max-bets/{pointTypeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveMaxBet(Guid pointTypeId, [FromBody] SaveMaxBetRequest? request)
    {
        if (request?.MaxBet is not { } maxBet) return BadRequestProblem("A max bet is required.");
        if (maxBet is < 1 or > MaxBetSettings.MaximumAllowedBet)
        {
            return BadRequestProblem($"Max Bet must be between 1 and {MaxBetSettings.MaximumAllowedBet:N0}.");
        }
        if (await pointsSystem.GetPointTypeById(pointTypeId) is null) return NotFoundProblem();

        await WriteLock.WaitAsync();
        try
        {
            await MaxBetSettings.SetForPointTypeAsync(gameSettingsService, pointTypeId, maxBet);
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    [HttpGet("tax")]
    [ProducesResponseType(typeof(IReadOnlyList<TaxPolicyDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TaxPolicyDto>>> GetTax()
    {
        var entries = await TaxPointTypePolicySettings.LoadAsync(pointsSystem, gameSettingsService);
        return Ok(entries
            .OrderBy(e => e.PointType.Name, StringComparer.OrdinalIgnoreCase)
            .Select(e => new TaxPolicyDto(
                e.PointType.Id,
                e.PointType.Name,
                e.Policy.Enabled,
                e.Policy.InactiveDays,
                e.Policy.MinimumBalance,
                e.Policy.Percentage,
                e.Policy.MaximumDeduction))
            .ToList());
    }

    [HttpPut("tax/{pointTypeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveTax(Guid pointTypeId, [FromBody] SaveTaxPolicyRequest? request)
    {
        if (request is null) return BadRequestProblem("A request body is required.");
        if (request.InactiveDays is < 1 or > MaxInactiveDays)
        {
            return BadRequestProblem($"Inactive days must be between 1 and {MaxInactiveDays}.");
        }
        if (request.MinimumBalance < 0 || request.MaximumDeduction < 0) return BadRequestProblem("Tax amounts cannot be negative.");
        if (request.MinimumBalance > MaxSafeAmount || request.MaximumDeduction > MaxSafeAmount) return BadRequestProblem($"Tax amounts cannot exceed {MaxSafeAmount}.");
        if (request.Percentage is < 0 or > 100) return BadRequestProblem("Tax percentage must be between 0 and 100.");
        if (await pointsSystem.GetPointTypeById(pointTypeId) is null) return NotFoundProblem();

        await WriteLock.WaitAsync();
        try
        {
            await TaxPointTypePolicySettings.SaveAsync(gameSettingsService, new TaxPointTypePolicy
            {
                PointTypeId = pointTypeId,
                Enabled = request.Enabled,
                InactiveDays = request.InactiveDays,
                MinimumBalance = request.MinimumBalance,
                Percentage = request.Percentage,
                MaximumDeduction = request.MaximumDeduction,
            });
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    [HttpGet("top")]
    [ProducesResponseType(typeof(TopPointTypeDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TopPointTypeDto>> GetTop()
    {
        var pointType = await TopPointTypeSelection.GetDefaultAsync(pointsSystem, gameSettingsService);
        return Ok(new TopPointTypeDto(pointType.Id));
    }

    [HttpPut("top")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveTop([FromBody] PointTypeSelectionRequest? request)
    {
        if (request?.PointTypeId is not { } pointTypeId || pointTypeId == Guid.Empty) return BadRequestProblem("Select a point type.");
        if (await pointsSystem.GetPointTypeById(pointTypeId) is null) return BadRequestProblem("The selected point type no longer exists.");

        await WriteLock.WaitAsync();
        try
        {
            await TopPointTypeSelection.SaveDefaultAsync(gameSettingsService, pointTypeId);
        }
        finally
        {
            WriteLock.Release();
        }
        return NoContent();
    }

    internal static string NormalizeCommandName(string? value) =>
        (value ?? string.Empty).Trim().TrimStart('!').ToLowerInvariant();

    private sealed record NormalizedPointType(string Name, string Description, Dictionary<PointCommandType, string> Commands);

    private async Task<(NormalizedPointType? Value, string? Error)> NormalizeAsync(
        SavePointTypeRequest? request,
        List<PointType> existing,
        PointType? current)
    {
        if (request is null) return (null, "A request body is required.");
        if (request.Commands is null) return (null, "Command names are required.");

        var name = request.Name?.Trim() ?? string.Empty;
        var description = request.Description?.Trim() ?? string.Empty;
        if (name.Length == 0) return (null, "A name is required.");
        if (name.Length > MaxNameLength) return (null, $"Names are limited to {MaxNameLength} characters.");
        if (description.Length > MaxDescriptionLength) return (null, $"Descriptions are limited to {MaxDescriptionLength} characters.");
        if (existing.Any(p => p.Id != current?.Id && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return (null, $"A point type named \"{name}\" already exists.");
        }

        var commands = new Dictionary<PointCommandType, string>
        {
            [PointCommandType.Add] = NormalizeCommandName(request.Commands.Add),
            [PointCommandType.Remove] = NormalizeCommandName(request.Commands.Remove),
            [PointCommandType.Get] = NormalizeCommandName(request.Commands.Get),
            [PointCommandType.Set] = NormalizeCommandName(request.Commands.Set),
            [PointCommandType.AddActive] = NormalizeCommandName(request.Commands.AddActive),
        };
        foreach (var (type, command) in commands)
        {
            if (command.Length == 0) return (null, $"The {type} command name is required.");
            if (command.Length > MaxCommandLength) return (null, $"Command names are limited to {MaxCommandLength} characters.");
            if (command.Any(char.IsWhiteSpace)) return (null, $"The {type} command name cannot contain spaces.");
        }
        var duplicate = commands.Values.GroupBy(c => c).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null) return (null, $"!{duplicate.Key} is used more than once.");

        var otherCommands = existing
            .Where(p => p.Id != current?.Id)
            .SelectMany(p => p.PointCommands)
            .Select(c => c.CommandName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var currentCommands = current?.PointCommands
            .Select(c => c.CommandName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        foreach (var command in commands.Values)
        {
            if (otherCommands.Contains(command)) return (null, $"!{command} is already used by another point type.");
            if (!currentCommands.Contains(command) && await commandHelper.CommandExists(command))
            {
                return (null, $"!{command} is already used by another command.");
            }
        }

        return (new NormalizedPointType(name, description, commands), null);
    }

    private async Task<List<PointType>> GetOrderedPointTypesAsync() =>
        (await pointsSystem.GetPointTypes())
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Id)
            .ToList();

    private async Task<IReadOnlyList<MiscPointAssignment>> LoadMiscAssignmentsAsync()
    {
        var assignments = await pointsSystem.GetPointTypesForGames();
        var defaultPointType = await gameSettingsService.GetDefaultPointType();
        return MiscPointAssignmentFilter.Filter(assignments, defaultPointType);
    }

    private static PointTypeAdminDto ToDto(PointType pointType)
    {
        string CommandFor(PointCommandType type) =>
            pointType.PointCommands.FirstOrDefault(c => c.CommandType == type)?.CommandName ?? string.Empty;

        return new PointTypeAdminDto(
            pointType.Id,
            pointType.Name,
            pointType.Description,
            new PointTypeCommandsDto(
                CommandFor(PointCommandType.Add),
                CommandFor(PointCommandType.Remove),
                CommandFor(PointCommandType.Get),
                CommandFor(PointCommandType.Set),
                CommandFor(PointCommandType.AddActive)),
            new PassivePointsDto(
                pointType.PassivePointsEnabled,
                pointType.PassivePointsIntervalMinutes,
                pointType.PassivePointsAllViewers,
                pointType.PassivePointsActiveViewers,
                pointType.PassivePointsSubscribers));
    }

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem() =>
        Problem(title: "Not found", detail: "That point type no longer exists.", statusCode: StatusCodes.Status404NotFound);
}
