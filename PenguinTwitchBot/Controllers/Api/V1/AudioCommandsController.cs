using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Commands.AudioCommand;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/audio-commands")]
[Produces("application/json")]
public sealed class AudioCommandsController(
    AudioCommands audioCommandService,
    IAlias aliasService,
    MediaUploadService mediaUploadService) : ControllerBase
{
    private const int MaxPageSize = 200;

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AudioCommandsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AudioCommandsResponseDto>> GetAudioCommands(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var tempCommands = new List<InternalAudioRow>();
        var audioCommands = audioCommandService.GetAudioCommands();
        foreach (var command in audioCommands.Where(x => !x.Value.Disabled && !x.Value.ExcludeFromUi))
        {
            tempCommands.Add(new InternalAudioRow(
                Command: "!" + command.Value.CommandName,
                UserCooldown: command.Value.UserCooldown,
                GlobalCooldown: command.Value.GlobalCooldown,
                Rank: command.Value.MinimumRank,
                Cost: command.Value.Cost,
                Description: string.IsNullOrWhiteSpace(command.Value.Description) ? command.Value.AudioFile : command.Value.Description,
                AudioUrl: mediaUploadService.ResolveAudioUrl(command.Value.AudioFile),
                Category: string.IsNullOrWhiteSpace(command.Value.Category) ? "Sounds" : command.Value.Category,
                SpecificUser: command.Value.SpecificUserOnly,
                SpecificUsers: command.Value.SpecificUsersOnly));
        }

        var aliases = await aliasService.GetAliasesAsync();
        foreach (var alias in aliases)
        {
            var target = tempCommands.FirstOrDefault(x => x.Command.Equals("!" + alias.CommandName, StringComparison.OrdinalIgnoreCase));
            if (target == null) continue;
            tempCommands.Add(target with { Command = "!" + alias.AliasName });
        }

        var identityName = User.Identity?.Name;
        var filteredByUser = tempCommands.Where(x =>
            (string.IsNullOrWhiteSpace(x.SpecificUser) && x.SpecificUsers.Count == 0) ||
            (!string.IsNullOrWhiteSpace(identityName) &&
             ((x.SpecificUser != null && x.SpecificUser.Equals(identityName, StringComparison.OrdinalIgnoreCase)) ||
              x.SpecificUsers.Any(s => s.Equals(identityName, StringComparison.OrdinalIgnoreCase)))));

        var isElevated = User.Identity?.IsAuthenticated == true &&
                         (User.IsInRole("Moderator") || User.IsInRole("Streamer"));

        var visible = (isElevated
                ? filteredByUser
                : filteredByUser.Where(x => x.Rank < Rank.Moderator))
            .OrderBy(x => x.Command, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(x => x.Command, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var categories = visible
            .Select(x => x.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        IEnumerable<InternalAudioRow> query = visible;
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
                x.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var matched = query.ToList();
        var paged = matched
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new AudioCommandDto(
                Command: x.Command,
                Category: x.Category,
                Description: x.Description,
                AudioUrl: x.AudioUrl,
                Rank: x.Rank.ToString(),
                Cost: x.Cost,
                UserCooldown: x.UserCooldown,
                GlobalCooldown: x.GlobalCooldown))
            .ToList();

        return Ok(new AudioCommandsResponseDto(paged, matched.Count, page, pageSize, categories));
    }

    private sealed record InternalAudioRow(
        string Command,
        int UserCooldown,
        int GlobalCooldown,
        Rank Rank,
        int Cost,
        string Description,
        string? AudioUrl,
        string Category,
        string? SpecificUser,
        List<string> SpecificUsers);
}
