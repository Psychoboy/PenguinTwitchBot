using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Models.Api.V1;
using static PenguinTwitchBot.Controllers.Api.V1.FishingAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing/people")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class PeopleFishAdminController(
    IPeopleFishService peopleFish,
    IFishingHelpDataService helpDataService,
    IFishingOverlayDisplaySettingsService overlayDisplaySettingsService,
    IFishingAudioResolver audioResolver) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> GetState() => Ok(await BuildStateAsync());

    [HttpPut]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> Save([FromBody] PeopleFishSettings settings)
    {
        try
        {
            await peopleFish.SaveSettingsAsync(settings);
        }
        catch (ArgumentException ex)
        {
            return Problem(title: "Invalid People Fish settings", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        return await ChangedAsync();
    }

    [HttpPost("sync")]
    [ProducesResponseType(typeof(PeopleFishSyncResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishSyncResponse>> Sync([FromBody] PeopleFishSyncRequest? request, CancellationToken cancellationToken)
    {
        var result = await peopleFish.SyncAsync(request?.RefreshAvatars == true, cancellationToken);
        helpDataService.InvalidateCache();
        return Ok(new PeopleFishSyncResponse(result, await BuildStateAsync()));
    }

    [HttpPost("opt-out")]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> SetOptedOut([FromBody] PeopleFishOptOutRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return Problem(title: "Invalid request", detail: "Choose a person.", statusCode: StatusCodes.Status400BadRequest);
        await peopleFish.SetOptedOutAsync(request.UserId.Trim(), request.OptedOut);
        return await ChangedAsync();
    }

    [HttpPost("fish/{id:guid}/reset")]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> Reset(Guid id, [FromBody] PeopleFishResetRequest? request)
    {
        var fields = request?.Fields is > 0 ? (PersonFishOverrides)request.Fields.Value : AllOverrides;
        return await peopleFish.ResetAsync(id, fields & AllOverrides) ? await ChangedAsync() : NotPeopleFish();
    }

    [HttpPost("fish/{id:guid}/refresh-avatar")]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> RefreshAvatar(Guid id) =>
        await peopleFish.RefreshAvatarAsync(id) ? await ChangedAsync() : NotPeopleFish();

    [HttpPost("fish/{id:guid}/link")]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> Link(Guid id, [FromBody] PeopleFishLinkRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return Problem(title: "Invalid request", detail: "Choose a person.", statusCode: StatusCodes.Status400BadRequest);
        var error = await peopleFish.LinkAsync(id, request.UserId.Trim());
        return error == null
            ? await ChangedAsync()
            : Problem(title: "Could not link the fish", detail: error, statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpDelete("fish/{id:guid}/link")]
    [ProducesResponseType(typeof(PeopleFishStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeopleFishStateDto>> Unlink(Guid id) =>
        await peopleFish.UnlinkAsync(id) ? await ChangedAsync() : NotPeopleFish();

    private const PersonFishOverrides AllOverrides = PersonFishOverrides.Name | PersonFishOverrides.Image | PersonFishOverrides.Rarity
        | PersonFishOverrides.Gold | PersonFishOverrides.Weight | PersonFishOverrides.Category;

    private ObjectResult NotPeopleFish() =>
        Problem(title: "Not found", detail: "That isn't a people fish.", statusCode: StatusCodes.Status404NotFound);

    private async Task<ActionResult<PeopleFishStateDto>> ChangedAsync()
    {
        helpDataService.InvalidateCache();
        return Ok(await BuildStateAsync());
    }

    private async Task<PeopleFishStateDto> BuildStateAsync()
    {
        var settings = await peopleFish.GetSettingsAsync();
        var people = await peopleFish.GetPeopleAsync();
        var suggestions = await peopleFish.GetLinkSuggestionsAsync();
        var overlayDisplay = await overlayDisplaySettingsService.GetAsync();
        return new PeopleFishStateDto(
            settings,
            people.Select(p => new PeopleFishPersonDto(
                p.Candidate.Viewer.UserId,
                p.Candidate.Viewer.Username,
                p.Candidate.Viewer.DisplayName,
                p.Candidate.Viewer.LastSeen,
                p.Candidate.Viewer.isMod,
                p.Candidate.Viewer.isVip,
                p.Candidate.Viewer.isSub,
                p.Candidate.Role,
                p.Candidate.Exclusion,
                p.Fish == null ? null : MapFishDto(p.Fish, overlayDisplay, audioResolver))).ToList(),
            suggestions.Select(s => new PeopleFishLinkSuggestionDto(s.FishId, s.FishName, s.UserId, s.DisplayName)).ToList());
    }
}
