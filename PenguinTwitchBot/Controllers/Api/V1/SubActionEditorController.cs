using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Ai;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using static PenguinTwitchBot.Controllers.Api.V1.ActionsAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class SubActionEditorController(
    MediaUploadService mediaUploadService) : ControllerBase
{
    [HttpPost("subaction-schema")]
    [ProducesResponseType(typeof(SubActionSchemaResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<SubActionSchemaResponse>> GetSubActionSchema([FromBody] SubActionSchemaRequest request)
    {
        if (!Enum.TryParse<SubActionTypes>(request.SubActionType, true, out var subType) || subType == SubActionTypes.None)
        {
            return Problem(title: "Invalid sub-action type", detail: $"Unknown sub-action type '{request.SubActionType}'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var instance = CreateConcreteSubAction(
            subType,
            0,
            string.Empty,
            true,
            properties: ConvertJsonElementDictionary(request.Values),
            overrideEnabledFromOuter: false);
        instance = MinigameSubActionMigrationHelper.UpgradeLegacySubAction(instance);
        var effectiveType = instance.SubActionTypes;

        if (instance is OpenAiType)
        {
            var openAiModelService = HttpContext?.RequestServices.GetService<IOpenAiModelService>();
            if (openAiModelService != null && (openAiModelService.CachedModels == null || openAiModelService.CachedModels.Count == 0))
            {
                try
                {
                    await openAiModelService.GetAvailableTextModelsAsync();
                }
                catch
                {
                    // Fall back to default model options when OpenAI model lookup fails
                }
            }
        }

        var fields = await SubActionUIFieldEnhancer.GetEnhancedFieldsAsync(instance, HttpContext?.RequestServices);
        var values = instance is ISubActionUIProvider provider ? provider.GetValues() : new Dictionary<string, object?>();
        var validationError = instance is ISubActionUIProvider validator ? validator.Validate(values) : null;
        var metadata = SubActionRegistry.GetMetadata(effectiveType);

        var fieldDtos = fields.Select(f => new SubActionUIFieldDto(
            f.PropertyName,
            f.Label,
            f.HelperText,
            f.FieldType.ToString(),
            f.Required,
            f.DefaultValue,
            f.Lines,
            f.Min,
            f.Max,
            f.Step,
            f.Clearable,
            f.Options,
            f.SelectOptions?.Select(o => new SubActionSelectOptionDto(
                o.Name,
                !string.IsNullOrEmpty(o.Value) ? o.Value : o.Id.ToString())).ToList(),
            f.AllowCustomValue,
            f.Severity,
            f.DependsOn)).ToList();

        return Ok(new SubActionSchemaResponse(
            effectiveType.ToString(),
            fieldDtos,
            values,
            string.IsNullOrWhiteSpace(validationError) ? null : validationError,
            metadata?.DisplayName ?? effectiveType.ToString(),
            metadata?.Description));
    }

    [HttpGet("media-assets")]
    [ProducesResponseType(typeof(ActionMediaAssetsResponse), StatusCodes.Status200OK)]
    public ActionResult<ActionMediaAssetsResponse> GetMediaAssets()
    {
        var audioFiles = mediaUploadService.GetAudioFiles();
        var audioPreviewUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in audioFiles)
        {
            var url = mediaUploadService.ResolveAudioUrl(file);
            if (!string.IsNullOrEmpty(url))
            {
                audioPreviewUrls[file] = url;
            }
        }

        var alertMediaFiles = mediaUploadService.GetAlertMediaFiles();
        var companionAudioMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var companionAudioPreviewUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var media in alertMediaFiles)
        {
            var companion = mediaUploadService.GetCompanionAudioFileName(media);
            if (!string.IsNullOrEmpty(companion))
            {
                companionAudioMap[media] = companion;
                var url = mediaUploadService.ResolveAlertSoundUrl(companion);
                if (!string.IsNullOrEmpty(url))
                {
                    companionAudioPreviewUrls[companion] = url;
                }
            }
        }

        return Ok(new ActionMediaAssetsResponse(
            audioFiles,
            audioPreviewUrls,
            alertMediaFiles,
            companionAudioMap,
            companionAudioPreviewUrls));
    }

    [HttpPost("alert-media/upload")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadedMediaFileResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UploadedMediaFileResponse>> UploadAlertMedia(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "No file uploaded", detail: "Please choose an image or video file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadAlertMediaAsync(stream, file.FileName);
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload media file.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new UploadedMediaFileResponse(result.FileName));
    }

    [HttpPost("alert-media/upload-companion")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    [ProducesResponseType(typeof(UploadedMediaFileResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UploadedMediaFileResponse>> UploadAlertCompanionAudio([FromForm] string? mediaFileName, IFormFile? file)
    {
        if (string.IsNullOrWhiteSpace(mediaFileName))
        {
            return Problem(title: "Media file required", detail: "Select or upload an image/video file first.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (file == null || file.Length == 0)
        {
            return Problem(title: "No file uploaded", detail: "Please choose an audio file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadAlertCompanionAudioAsync(stream, mediaFileName, file.FileName);
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload companion audio.", statusCode: StatusCodes.Status400BadRequest);
        }

        var previewUrl = mediaUploadService.ResolveAlertSoundUrl(result.FileName);
        return Ok(new UploadedMediaFileResponse(result.FileName, previewUrl));
    }
}
