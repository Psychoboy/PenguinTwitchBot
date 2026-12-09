using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Commands.AudioCommand;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record CommandPointTypeDto(Guid Id, string Name);

public sealed record DefaultCommandAdminDto(
    Guid Id,
    string CommandName,
    string CustomCommandName,
    string ModuleName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool DisabledByFeature,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi);

public sealed record UpdateDefaultCommandRequest(
    string CustomCommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi);

public sealed record AliasAdminDto(Guid Id, string AliasName, string CommandName);
public sealed record SaveAliasRequest(string AliasName, string CommandName);

public sealed record ExternalCommandAdminDto(
    Guid Id,
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi);

public sealed record SaveExternalCommandRequest(
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi);

public sealed record ActionCommandAdminDto(
    Guid Id,
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi);

public sealed record SaveActionCommandRequest(
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi);

public sealed record KeywordAdminDto(
    Guid Id,
    string CommandName,
    string Response,
    string Category,
    string Description,
    string MinimumRank,
    int UserCooldown,
    int GlobalCooldown,
    bool IsRegex,
    bool IsCaseSensitive,
    bool Disabled);

public sealed record SaveKeywordRequest(
    string CommandName,
    string Response,
    string Category,
    string Description,
    string MinimumRank,
    int UserCooldown,
    int GlobalCooldown,
    bool IsRegex,
    bool IsCaseSensitive,
    bool Disabled);

public sealed record AudioCommandAdminDto(
    Guid Id,
    string CommandName,
    string AudioFile,
    string? PreviewUrl,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled);

public sealed record AudioCommandsAdminStateDto(
    IReadOnlyList<AudioCommandAdminDto> Commands,
    IReadOnlyList<string> AvailableAudioFiles,
    IReadOnlyList<CommandPointTypeDto> PointTypes);

public sealed record SaveAudioCommandRequest(
    string CommandName,
    string AudioFile,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled);

public sealed record ActiveCooldownDto(
    Guid Id,
    string CommandName,
    string UserName,
    bool IsGlobal,
    DateTime ExpiresAtUtc);

[ApiController]
[Route("api/v1/admin/commands")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class CommandsAdminController(
    ICommandHandler commandHandler,
    IAlias aliasService,
    IActionCommandService actionCommandService,
    IActionKeywordService keywordService,
    AudioCommands audioCommands,
    IPointsSystem pointsSystem,
    MediaUploadService mediaUploadService) : ControllerBase
{
    [HttpGet("point-types")]
    public async Task<ActionResult<IReadOnlyList<CommandPointTypeDto>>> GetPointTypes()
    {
        var pts = await pointsSystem.GetPointTypes();
        return Ok(pts.Select(p => new CommandPointTypeDto(p.Id, p.Name)).ToList());
    }

    // --- Default Commands ---
    [HttpGet("default")]
    public async Task<ActionResult<IReadOnlyList<DefaultCommandAdminDto>>> GetDefaultCommands()
    {
        var list = await commandHandler.GetDefaultCommandsFromDb();
        return Ok(list.OrderBy(c => c.CustomCommandName, StringComparer.OrdinalIgnoreCase).Select(c => new DefaultCommandAdminDto(
            c.Id,
            c.CommandName,
            c.CustomCommandName,
            c.ModuleName,
            c.Category,
            c.Description,
            c.MinimumRank.ToString(),
            c.Cost,
            c.PointTypeId,
            c.UserCooldown,
            c.GlobalCooldown,
            c.Disabled,
            c.DisabledByFeature,
            c.SayCooldown,
            c.SayRankRequirement,
            c.ExcludeFromUi)).ToList());
    }

    [HttpPut("default/{id:guid}")]
    public async Task<IActionResult> UpdateDefaultCommand(Guid id, [FromBody] UpdateDefaultCommandRequest request)
    {
        var existing = await commandHandler.GetDefaultCommandById(id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Default command not found.", statusCode: StatusCodes.Status404NotFound);
        }

        existing.CustomCommandName = string.IsNullOrWhiteSpace(request.CustomCommandName) ? existing.CommandName : request.CustomCommandName.Trim();
        existing.Category = request.Category?.Trim() ?? string.Empty;
        existing.Description = request.Description?.Trim() ?? string.Empty;
        if (Enum.TryParse<Rank>(request.MinimumRank, true, out var rank)) existing.MinimumRank = rank;
        existing.Cost = Math.Max(0, request.Cost);
        existing.PointTypeId = request.PointTypeId;
        existing.UserCooldown = Math.Max(0, request.UserCooldown);
        existing.GlobalCooldown = Math.Max(0, request.GlobalCooldown);
        existing.Disabled = request.Disabled;
        existing.SayCooldown = request.SayCooldown;
        existing.SayRankRequirement = request.SayRankRequirement;
        existing.ExcludeFromUi = request.ExcludeFromUi;

        await commandHandler.UpdateDefaultCommand(existing);
        return NoContent();
    }

    // --- Aliases ---
    [HttpGet("aliases")]
    public async Task<ActionResult<IReadOnlyList<AliasAdminDto>>> GetAliases()
    {
        var list = await aliasService.GetAliasesAsync();
        return Ok(list.OrderBy(a => a.AliasName, StringComparer.OrdinalIgnoreCase)
            .Select(a => new AliasAdminDto(a.Id, a.AliasName, a.CommandName))
            .ToList());
    }

    [HttpPost("aliases")]
    public async Task<ActionResult<AliasAdminDto>> CreateAlias([FromBody] SaveAliasRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.AliasName) || string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Invalid alias", detail: "Alias name and target command are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new AliasModel { AliasName = request.AliasName.Trim(), CommandName = request.CommandName.Trim() };
        await aliasService.CreateOrUpdateAliasAsync(entity);
        return StatusCode(StatusCodes.Status201Created, new AliasAdminDto(entity.Id, entity.AliasName, entity.CommandName));
    }

    [HttpPut("aliases/{id:guid}")]
    public async Task<ActionResult<AliasAdminDto>> UpdateAlias(Guid id, [FromBody] SaveAliasRequest request)
    {
        var existing = await aliasService.GetAliasAsync(id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Alias not found.", statusCode: StatusCodes.Status404NotFound);
        }

        existing.AliasName = request.AliasName.Trim();
        existing.CommandName = request.CommandName.Trim();
        await aliasService.CreateOrUpdateAliasAsync(existing);
        return Ok(new AliasAdminDto(existing.Id, existing.AliasName, existing.CommandName));
    }

    [HttpDelete("aliases/{id:guid}")]
    public async Task<IActionResult> DeleteAlias(Guid id)
    {
        var existing = await aliasService.GetAliasAsync(id);
        if (existing == null) return NotFound();
        await aliasService.DeleteAliasAsync(existing);
        return NoContent();
    }

    // --- External Commands ---
    [HttpGet("external")]
    public async Task<ActionResult<IReadOnlyList<ExternalCommandAdminDto>>> GetExternalCommands()
    {
        var list = await commandHandler.GetExternalCommands();
        return Ok(list.OrderBy(c => c.CommandName, StringComparer.OrdinalIgnoreCase)
            .Select(c => new ExternalCommandAdminDto(
                c.Id,
                c.CommandName,
                c.Category,
                c.Description,
                c.MinimumRank.ToString(),
                c.Cost,
                c.UserCooldown,
                c.GlobalCooldown,
                c.Disabled,
                c.ExcludeFromUi))
            .ToList());
    }

    [HttpPost("external")]
    public async Task<ActionResult<ExternalCommandAdminDto>> CreateExternalCommand([FromBody] SaveExternalCommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Command name required", detail: "Command name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new ExternalCommands
        {
            CommandName = request.CommandName.Trim(),
            Category = request.Category?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            MinimumRank = Enum.TryParse<Rank>(request.MinimumRank, true, out var rank) ? rank : Rank.Viewer,
            Cost = Math.Max(0, request.Cost),
            UserCooldown = Math.Max(0, request.UserCooldown),
            GlobalCooldown = Math.Max(0, request.GlobalCooldown),
            Disabled = request.Disabled,
            ExcludeFromUi = request.ExcludeFromUi
        };

        await commandHandler.AddOrUpdateExternalCommand(entity);
        return StatusCode(StatusCodes.Status201Created, new ExternalCommandAdminDto(
            entity.Id, entity.CommandName, entity.Category, entity.Description,
            entity.MinimumRank.ToString(), entity.Cost, entity.UserCooldown, entity.GlobalCooldown,
            entity.Disabled, entity.ExcludeFromUi));
    }

    [HttpPut("external/{id:guid}")]
    public async Task<IActionResult> UpdateExternalCommand(Guid id, [FromBody] SaveExternalCommandRequest request)
    {
        var existing = await commandHandler.GetExternalCommand(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        existing.Category = request.Category?.Trim() ?? string.Empty;
        existing.Description = request.Description?.Trim() ?? string.Empty;
        if (Enum.TryParse<Rank>(request.MinimumRank, true, out var rank)) existing.MinimumRank = rank;
        existing.Cost = Math.Max(0, request.Cost);
        existing.UserCooldown = Math.Max(0, request.UserCooldown);
        existing.GlobalCooldown = Math.Max(0, request.GlobalCooldown);
        existing.Disabled = request.Disabled;
        existing.ExcludeFromUi = request.ExcludeFromUi;

        await commandHandler.AddOrUpdateExternalCommand(existing);
        return NoContent();
    }

    [HttpDelete("external/{id:guid}")]
    public async Task<IActionResult> DeleteExternalCommand(Guid id)
    {
        var existing = await commandHandler.GetExternalCommand(id);
        if (existing == null) return NotFound();
        await commandHandler.DeleteExternalCommand(existing);
        return NoContent();
    }

    // --- Action Commands ---
    [HttpGet("action-commands")]
    public async Task<ActionResult<IReadOnlyList<ActionCommandAdminDto>>> GetActionCommands()
    {
        var list = await actionCommandService.GetAllAsync();
        return Ok(list.OrderBy(c => c.CommandName, StringComparer.OrdinalIgnoreCase)
            .Select(c => new ActionCommandAdminDto(
                c.Id, c.CommandName, c.Category, c.Description, c.MinimumRank.ToString(),
                c.Cost, c.PointTypeId, c.UserCooldown, c.GlobalCooldown, c.Disabled, c.ExcludeFromUi))
            .ToList());
    }

    [HttpPost("action-commands")]
    public async Task<ActionResult<ActionCommandAdminDto>> CreateActionCommand([FromBody] SaveActionCommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Command name required", detail: "Command name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await actionCommandService.AddAsync(new ActionCommand
        {
            CommandName = request.CommandName.Trim(),
            Category = request.Category?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            MinimumRank = Enum.TryParse<Rank>(request.MinimumRank, true, out var rank) ? rank : Rank.Viewer,
            Cost = Math.Max(0, request.Cost),
            PointTypeId = request.PointTypeId,
            UserCooldown = Math.Max(0, request.UserCooldown),
            GlobalCooldown = Math.Max(0, request.GlobalCooldown),
            Disabled = request.Disabled,
            ExcludeFromUi = request.ExcludeFromUi
        });

        return StatusCode(StatusCodes.Status201Created, new ActionCommandAdminDto(
            created.Id, created.CommandName, created.Category, created.Description, created.MinimumRank.ToString(),
            created.Cost, created.PointTypeId, created.UserCooldown, created.GlobalCooldown, created.Disabled, created.ExcludeFromUi));
    }

    [HttpPut("action-commands/{id:guid}")]
    public async Task<IActionResult> UpdateActionCommand(Guid id, [FromBody] SaveActionCommandRequest request)
    {
        var existing = await actionCommandService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        existing.Category = request.Category?.Trim() ?? string.Empty;
        existing.Description = request.Description?.Trim() ?? string.Empty;
        if (Enum.TryParse<Rank>(request.MinimumRank, true, out var rank)) existing.MinimumRank = rank;
        existing.Cost = Math.Max(0, request.Cost);
        existing.PointTypeId = request.PointTypeId;
        existing.UserCooldown = Math.Max(0, request.UserCooldown);
        existing.GlobalCooldown = Math.Max(0, request.GlobalCooldown);
        existing.Disabled = request.Disabled;
        existing.ExcludeFromUi = request.ExcludeFromUi;

        await actionCommandService.UpdateAsync(existing);
        return NoContent();
    }

    [HttpDelete("action-commands/{id:guid}")]
    public async Task<IActionResult> DeleteActionCommand(Guid id)
    {
        await actionCommandService.DeleteAsync(id);
        return NoContent();
    }

    // --- Keywords ---
    [HttpGet("keywords")]
    public async Task<ActionResult<IReadOnlyList<KeywordAdminDto>>> GetKeywords()
    {
        var list = await keywordService.GetAllAsync();
        return Ok(list.OrderBy(k => k.CommandName, StringComparer.OrdinalIgnoreCase)
            .Select(k => new KeywordAdminDto(
                k.Id, k.CommandName, k.Response, k.Category, k.Description,
                k.MinimumRank.ToString(), k.UserCooldown, k.GlobalCooldown,
                k.IsRegex, k.IsCaseSensitive, k.Disabled))
            .ToList());
    }

    [HttpPost("keywords")]
    public async Task<ActionResult<KeywordAdminDto>> CreateKeyword([FromBody] SaveKeywordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Keyword required", detail: "Keyword text is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var created = await keywordService.AddAsync(new ActionKeyword
        {
            CommandName = request.CommandName.Trim(),
            Response = request.Response ?? string.Empty,
            Category = request.Category?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            MinimumRank = Enum.TryParse<Rank>(request.MinimumRank, true, out var rank) ? rank : Rank.Viewer,
            UserCooldown = Math.Max(0, request.UserCooldown),
            GlobalCooldown = Math.Max(0, request.GlobalCooldown),
            IsRegex = request.IsRegex,
            IsCaseSensitive = request.IsCaseSensitive,
            Disabled = request.Disabled
        });

        return StatusCode(StatusCodes.Status201Created, new KeywordAdminDto(
            created.Id, created.CommandName, created.Response, created.Category, created.Description,
            created.MinimumRank.ToString(), created.UserCooldown, created.GlobalCooldown,
            created.IsRegex, created.IsCaseSensitive, created.Disabled));
    }

    [HttpPut("keywords/{id:guid}")]
    public async Task<IActionResult> UpdateKeyword(Guid id, [FromBody] SaveKeywordRequest request)
    {
        var existing = await keywordService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        existing.Response = request.Response ?? string.Empty;
        existing.Category = request.Category?.Trim() ?? string.Empty;
        existing.Description = request.Description?.Trim() ?? string.Empty;
        if (Enum.TryParse<Rank>(request.MinimumRank, true, out var rank)) existing.MinimumRank = rank;
        existing.UserCooldown = Math.Max(0, request.UserCooldown);
        existing.GlobalCooldown = Math.Max(0, request.GlobalCooldown);
        existing.IsRegex = request.IsRegex;
        existing.IsCaseSensitive = request.IsCaseSensitive;
        existing.Disabled = request.Disabled;

        await keywordService.UpdateAsync(existing);
        return NoContent();
    }

    [HttpDelete("keywords/{id:guid}")]
    public async Task<IActionResult> DeleteKeyword(Guid id)
    {
        await keywordService.DeleteAsync(id);
        return NoContent();
    }

    // --- Audio Commands ---
    [HttpGet("audio-commands")]
    public async Task<ActionResult<AudioCommandsAdminStateDto>> GetAudioCommands()
    {
        var list = await audioCommands.GetAllAsync();
        var files = mediaUploadService.GetAudioFiles();
        var pts = await pointsSystem.GetPointTypes();

        return Ok(new AudioCommandsAdminStateDto(
            list.OrderBy(a => a.CommandName, StringComparer.OrdinalIgnoreCase)
                .Select(a => new AudioCommandAdminDto(
                    a.Id, a.CommandName, a.AudioFile, mediaUploadService.ResolveAudioUrl(a.AudioFile),
                    a.Category, a.Description, a.MinimumRank.ToString(), a.Cost, a.PointTypeId,
                    a.UserCooldown, a.GlobalCooldown, a.Disabled))
                .ToList(),
            files,
            pts.Select(p => new CommandPointTypeDto(p.Id, p.Name)).ToList()));
    }

    [HttpPost("audio-commands")]
    public async Task<ActionResult<AudioCommandAdminDto>> CreateAudioCommand([FromBody] SaveAudioCommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName) || string.IsNullOrWhiteSpace(request.AudioFile))
        {
            return Problem(title: "Invalid audio command", detail: "Command name and audio file are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new AudioCommand
        {
            CommandName = request.CommandName.Trim(),
            AudioFile = request.AudioFile.Trim(),
            Category = request.Category?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            MinimumRank = Enum.TryParse<Rank>(request.MinimumRank, true, out var rank) ? rank : Rank.Viewer,
            Cost = Math.Max(0, request.Cost),
            PointTypeId = request.PointTypeId,
            UserCooldown = Math.Max(0, request.UserCooldown),
            GlobalCooldown = Math.Max(0, request.GlobalCooldown),
            Disabled = request.Disabled
        };

        await audioCommands.AddAudioCommand(entity);
        return StatusCode(StatusCodes.Status201Created, new AudioCommandAdminDto(
            entity.Id, entity.CommandName, entity.AudioFile, mediaUploadService.ResolveAudioUrl(entity.AudioFile),
            entity.Category, entity.Description, entity.MinimumRank.ToString(), entity.Cost, entity.PointTypeId,
            entity.UserCooldown, entity.GlobalCooldown, entity.Disabled));
    }

    [HttpPut("audio-commands/{id:guid}")]
    public async Task<IActionResult> UpdateAudioCommand(Guid id, [FromBody] SaveAudioCommandRequest request)
    {
        var existing = await audioCommands.GetAudioCommand(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        existing.AudioFile = request.AudioFile.Trim();
        existing.Category = request.Category?.Trim() ?? string.Empty;
        existing.Description = request.Description?.Trim() ?? string.Empty;
        if (Enum.TryParse<Rank>(request.MinimumRank, true, out var rank)) existing.MinimumRank = rank;
        existing.Cost = Math.Max(0, request.Cost);
        existing.PointTypeId = request.PointTypeId;
        existing.UserCooldown = Math.Max(0, request.UserCooldown);
        existing.GlobalCooldown = Math.Max(0, request.GlobalCooldown);
        existing.Disabled = request.Disabled;

        await audioCommands.SaveAudioCommand(existing);
        return NoContent();
    }

    [HttpDelete("audio-commands/{id:guid}")]
    public async Task<IActionResult> DeleteAudioCommand(Guid id)
    {
        var existing = await audioCommands.GetAudioCommand(id);
        if (existing == null) return NotFound();
        await audioCommands.DeleteAudioCommand(existing);
        return NoContent();
    }

    // --- Active Command Cooldowns ---
    [HttpGet("cooldowns")]
    public async Task<ActionResult<IReadOnlyList<ActiveCooldownDto>>> GetActiveCooldowns()
    {
        var list = await commandHandler.GetCurrentCooldowns();
        return Ok(list.Select(c => new ActiveCooldownDto(
            c.Id,
            c.CommandName,
            c.UserName,
            c.IsGlobal,
            DateTime.SpecifyKind(c.IsGlobal ? c.NextGlobalCooldownTime : c.NextUserCooldownTime, DateTimeKind.Utc)))
            .ToList());
    }

    [HttpDelete("cooldowns/{id:guid}")]
    public async Task<IActionResult> ResetCooldown(Guid id)
    {
        var list = await commandHandler.GetCurrentCooldowns();
        var match = list.FirstOrDefault(c => c.Id == id);
        if (match == null) return NotFound();
        await commandHandler.ResetCooldown(match);
        return NoContent();
    }
}
