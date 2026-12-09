using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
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
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool DisabledByFeature,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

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
    bool ExcludeFromUi,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record AliasAdminDto(Guid Id, string AliasName, string CommandName);
public sealed record SaveAliasRequest(string AliasName, string CommandName);

public sealed record ExternalCommandAdminDto(
    Guid Id,
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record SaveExternalCommandRequest(
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    int Cost,
    int UserCooldown,
    int GlobalCooldown,
    bool Disabled,
    bool ExcludeFromUi,
    Guid? PointTypeId = null,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record LinkedCommandActionDto(
    Guid Id,
    string Name,
    string? Group,
    bool Enabled,
    int SubActionCount);

public sealed record ActionCommandAdminDto(
    Guid Id,
    string CommandName,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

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
    bool ExcludeFromUi,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record KeywordAdminDto(
    Guid Id,
    string CommandName,
    string Response,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool IsRegex,
    bool IsCaseSensitive,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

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
    bool Disabled,
    int Cost = 0,
    Guid? PointTypeId = null,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool ExcludeFromUi = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

public sealed record AudioCommandAdminDto(
    Guid Id,
    string CommandName,
    string AudioFile,
    string? PreviewUrl,
    string Category,
    string Description,
    string MinimumRank,
    IReadOnlyList<string> SpecificRanks,
    string? SpecificUserOnly,
    IReadOnlyList<string> SpecificUsersOnly,
    int Cost,
    Guid? PointTypeId,
    int UserCooldown,
    int UserCooldownMax,
    int GlobalCooldown,
    int GlobalCooldownMax,
    bool Disabled,
    bool SayCooldown,
    bool SayRankRequirement,
    bool ExcludeFromUi,
    bool SourceOnly);

public sealed record AudioCommandsAdminStateDto(
    IReadOnlyList<AudioCommandAdminDto> Commands,
    IReadOnlyList<string> AvailableAudioFiles,
    IReadOnlyList<CommandPointTypeDto> PointTypes,
    IReadOnlyDictionary<string, string>? AudioFilePreviewUrls = null);

public sealed record AudioUploadResultDto(
    string BaseName,
    string FileName,
    string? PreviewUrl);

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
    bool Disabled,
    int UserCooldownMax = 0,
    int GlobalCooldownMax = 0,
    bool SayCooldown = true,
    bool SayRankRequirement = false,
    bool ExcludeFromUi = false,
    bool SourceOnly = true,
    string? SpecificUserOnly = null,
    IReadOnlyList<string>? SpecificUsersOnly = null,
    IReadOnlyList<string>? SpecificRanks = null);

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
            c.SpecificRanks.Select(r => r.ToString()).ToList(),
            c.SpecificUserOnly,
            c.SpecificUsersOnly.ToList(),
            c.Cost,
            c.PointTypeId,
            c.UserCooldown,
            c.UserCooldownMax,
            c.GlobalCooldown,
            c.GlobalCooldownMax,
            c.Disabled,
            c.DisabledByFeature,
            c.SayCooldown,
            c.SayRankRequirement,
            c.ExcludeFromUi,
            c.SourceOnly)).ToList());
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
        ApplyBaseProperties(
            existing,
            request.Category,
            request.Description,
            request.MinimumRank,
            request.SpecificRanks,
            request.SpecificUserOnly,
            request.SpecificUsersOnly,
            request.Cost,
            request.PointTypeId,
            request.UserCooldown,
            request.UserCooldownMax,
            request.GlobalCooldown,
            request.GlobalCooldownMax,
            request.Disabled,
            request.SayCooldown,
            request.SayRankRequirement,
            request.ExcludeFromUi,
            request.SourceOnly);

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
            .Select(ToExternalDto)
            .ToList());
    }

    [HttpPost("external")]
    public async Task<ActionResult<ExternalCommandAdminDto>> CreateExternalCommand([FromBody] SaveExternalCommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Command name required", detail: "Command name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new ExternalCommands { CommandName = request.CommandName.Trim() };
        ApplyBaseProperties(
            entity, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

        await commandHandler.AddOrUpdateExternalCommand(entity);
        return StatusCode(StatusCodes.Status201Created, ToExternalDto(entity));
    }

    [HttpPut("external/{id:guid}")]
    public async Task<IActionResult> UpdateExternalCommand(Guid id, [FromBody] SaveExternalCommandRequest request)
    {
        var existing = await commandHandler.GetExternalCommand(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        ApplyBaseProperties(
            existing, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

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
            .Select(ToActionCommandDto)
            .ToList());
    }

    [HttpPost("action-commands")]
    public async Task<ActionResult<ActionCommandAdminDto>> CreateActionCommand([FromBody] SaveActionCommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Command name required", detail: "Command name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new ActionCommand { CommandName = request.CommandName.Trim() };
        ApplyBaseProperties(
            entity, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

        var created = await actionCommandService.AddAsync(entity);
        return StatusCode(StatusCodes.Status201Created, ToActionCommandDto(created));
    }

    [HttpPut("action-commands/{id:guid}")]
    public async Task<IActionResult> UpdateActionCommand(Guid id, [FromBody] SaveActionCommandRequest request)
    {
        var existing = await actionCommandService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        ApplyBaseProperties(
            existing, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

        await actionCommandService.UpdateAsync(existing);
        return NoContent();
    }

    [HttpGet("action-commands/{id:guid}/actions")]
    public async Task<ActionResult<IReadOnlyList<LinkedCommandActionDto>>> GetActionsForActionCommand(Guid id)
    {
        var actionService = HttpContext?.RequestServices.GetService<IActionManagementService>();
        if (actionService == null) return Ok(Array.Empty<LinkedCommandActionDto>());

        var all = await actionService.GetAllActionsAsync();
        var matching = all
            .Where(a => a.Triggers != null && a.Triggers.Any(t => t.CommandId == id))
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(a => new LinkedCommandActionDto(a.Id, a.Name, a.Group, a.Enabled, a.SubActions?.Count ?? 0))
            .ToList();
        return Ok(matching);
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
            .Select(ToKeywordDto)
            .ToList());
    }

    [HttpPost("keywords")]
    public async Task<ActionResult<KeywordAdminDto>> CreateKeyword([FromBody] SaveKeywordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandName))
        {
            return Problem(title: "Keyword required", detail: "Keyword text is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var trimmedName = request.CommandName.Trim();
        if (await keywordService.KeywordExistsAsync(trimmedName))
        {
            return Problem(
                title: "Duplicate keyword",
                detail: $"Keyword '{trimmedName}' already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var entity = new ActionKeyword
        {
            CommandName = trimmedName,
            Response = request.Response ?? string.Empty,
            IsRegex = request.IsRegex,
            IsCaseSensitive = request.IsCaseSensitive
        };
        ApplyBaseProperties(
            entity, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

        var created = await keywordService.AddAsync(entity);
        return StatusCode(StatusCodes.Status201Created, ToKeywordDto(created));
    }

    [HttpPut("keywords/{id:guid}")]
    public async Task<IActionResult> UpdateKeyword(Guid id, [FromBody] SaveKeywordRequest request)
    {
        var existing = await keywordService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        existing.Response = request.Response ?? string.Empty;
        existing.IsRegex = request.IsRegex;
        existing.IsCaseSensitive = request.IsCaseSensitive;
        ApplyBaseProperties(
            existing, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

        await keywordService.UpdateAsync(existing);
        return NoContent();
    }

    [HttpGet("keywords/{id:guid}/actions")]
    public async Task<ActionResult<IReadOnlyList<LinkedCommandActionDto>>> GetKeywordLinkedActions(Guid id)
    {
        var actionService = HttpContext?.RequestServices.GetService<IActionManagementService>();
        if (actionService == null) return Ok(Array.Empty<LinkedCommandActionDto>());

        var actions = await actionService.GetActionsByKeywordIdAsync(id);
        var matching = actions
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(a => new LinkedCommandActionDto(a.Id, a.Name, a.Group, a.Enabled, a.SubActions?.Count ?? 0))
            .ToList();
        return Ok(matching);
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
        var previewUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var resolved = mediaUploadService.ResolveAudioUrl(file);
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                previewUrls[file] = resolved;
            }
        }

        return Ok(new AudioCommandsAdminStateDto(
            list.OrderBy(a => a.CommandName, StringComparer.OrdinalIgnoreCase)
                .Select(ToAudioDto)
                .ToList(),
            files,
            pts.Select(p => new CommandPointTypeDto(p.Id, p.Name)).ToList(),
            previewUrls));
    }

    [HttpPost("audio-commands/upload")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<AudioUploadResultDto>> UploadAudioFile([FromForm] IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "No file provided", detail: "Please select an audio file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadAudioAsync(stream, file.FileName);
        if (!result.Success || string.IsNullOrWhiteSpace(result.BaseName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload audio file.", statusCode: StatusCodes.Status400BadRequest);
        }

        var previewUrl = mediaUploadService.ResolveAudioUrl(result.BaseName);
        return Ok(new AudioUploadResultDto(result.BaseName, result.FileName ?? file.FileName, previewUrl));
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
            AudioFile = request.AudioFile.Trim()
        };
        ApplyBaseProperties(
            entity, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

        await audioCommands.AddAudioCommand(entity);
        return StatusCode(StatusCodes.Status201Created, ToAudioDto(entity));
    }

    [HttpPut("audio-commands/{id:guid}")]
    public async Task<IActionResult> UpdateAudioCommand(Guid id, [FromBody] SaveAudioCommandRequest request)
    {
        var existing = await audioCommands.GetAudioCommand(id);
        if (existing == null) return NotFound();

        existing.CommandName = request.CommandName.Trim();
        existing.AudioFile = request.AudioFile.Trim();
        ApplyBaseProperties(
            existing, request.Category, request.Description, request.MinimumRank, request.SpecificRanks,
            request.SpecificUserOnly, request.SpecificUsersOnly, request.Cost, request.PointTypeId,
            request.UserCooldown, request.UserCooldownMax, request.GlobalCooldown, request.GlobalCooldownMax,
            request.Disabled, request.SayCooldown, request.SayRankRequirement, request.ExcludeFromUi, request.SourceOnly);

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

    private static void ApplyBaseProperties(
        BaseCommandProperties target,
        string? category,
        string? description,
        string? minimumRank,
        IReadOnlyList<string>? specificRanks,
        string? specificUserOnly,
        IReadOnlyList<string>? specificUsersOnly,
        int cost,
        Guid? pointTypeId,
        int userCooldown,
        int userCooldownMax,
        int globalCooldown,
        int globalCooldownMax,
        bool disabled,
        bool sayCooldown,
        bool sayRankRequirement,
        bool excludeFromUi,
        bool sourceOnly)
    {
        target.Category = category?.Trim() ?? string.Empty;
        target.Description = description?.Trim() ?? string.Empty;
        if (Enum.TryParse<Rank>(minimumRank, true, out var parsedRank))
        {
            target.MinimumRank = parsedRank;
        }
        target.SpecificRanks = (specificRanks ?? [])
            .Select(r => Enum.TryParse<Rank>(r, true, out var parsed) ? (Rank?)parsed : null)
            .Where(r => r.HasValue)
            .Select(r => r!.Value)
            .Distinct()
            .ToList();
        target.SpecificUserOnly = string.IsNullOrWhiteSpace(specificUserOnly) ? null : specificUserOnly.Trim();
        target.SpecificUsersOnly = (specificUsersOnly ?? [])
            .Select(u => u.Trim())
            .Where(u => !string.IsNullOrEmpty(u))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        target.Cost = Math.Max(0, cost);
        target.PointTypeId = pointTypeId;
        target.UserCooldown = Math.Max(0, userCooldown);
        target.UserCooldownMax = Math.Max(0, userCooldownMax);
        target.GlobalCooldown = Math.Max(0, globalCooldown);
        target.GlobalCooldownMax = Math.Max(0, globalCooldownMax);
        target.Disabled = disabled;
        target.SayCooldown = sayCooldown;
        target.SayRankRequirement = sayRankRequirement;
        target.ExcludeFromUi = excludeFromUi;
        target.SourceOnly = sourceOnly;
    }

    private static ExternalCommandAdminDto ToExternalDto(ExternalCommands c) => new(
        c.Id, c.CommandName, c.Category, c.Description, c.MinimumRank.ToString(),
        c.SpecificRanks.Select(r => r.ToString()).ToList(), c.SpecificUserOnly, c.SpecificUsersOnly.ToList(),
        c.Cost, c.PointTypeId, c.UserCooldown, c.UserCooldownMax, c.GlobalCooldown, c.GlobalCooldownMax,
        c.Disabled, c.SayCooldown, c.SayRankRequirement, c.ExcludeFromUi, c.SourceOnly);

    private static ActionCommandAdminDto ToActionCommandDto(ActionCommand c) => new(
        c.Id, c.CommandName, c.Category, c.Description, c.MinimumRank.ToString(),
        c.SpecificRanks.Select(r => r.ToString()).ToList(), c.SpecificUserOnly, c.SpecificUsersOnly.ToList(),
        c.Cost, c.PointTypeId, c.UserCooldown, c.UserCooldownMax, c.GlobalCooldown, c.GlobalCooldownMax,
        c.Disabled, c.SayCooldown, c.SayRankRequirement, c.ExcludeFromUi, c.SourceOnly);

    private static KeywordAdminDto ToKeywordDto(ActionKeyword k) => new(
        k.Id, k.CommandName, k.Response, k.Category, k.Description, k.MinimumRank.ToString(),
        k.SpecificRanks.Select(r => r.ToString()).ToList(), k.SpecificUserOnly, k.SpecificUsersOnly.ToList(),
        k.Cost, k.PointTypeId, k.UserCooldown, k.UserCooldownMax, k.GlobalCooldown, k.GlobalCooldownMax,
        k.IsRegex, k.IsCaseSensitive, k.Disabled, k.SayCooldown, k.SayRankRequirement, k.ExcludeFromUi, k.SourceOnly);

    private AudioCommandAdminDto ToAudioDto(AudioCommand a) => new(
        a.Id, a.CommandName, a.AudioFile, mediaUploadService.ResolveAudioUrl(a.AudioFile),
        a.Category, a.Description, a.MinimumRank.ToString(),
        a.SpecificRanks.Select(r => r.ToString()).ToList(), a.SpecificUserOnly, a.SpecificUsersOnly.ToList(),
        a.Cost, a.PointTypeId, a.UserCooldown, a.UserCooldownMax, a.GlobalCooldown, a.GlobalCooldownMax,
        a.Disabled, a.SayCooldown, a.SayRankRequirement, a.ExcludeFromUi, a.SourceOnly);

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
