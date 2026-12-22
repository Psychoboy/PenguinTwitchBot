using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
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
    MediaUploadService mediaUploadService,
    IUploadLimitSettingsService uploadLimits) : ControllerBase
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

    private const int MaxPreviewValues = 30;
    private const int MaxPreviewVariables = 500;
    private const int MaxPreviewTextLength = 4000;

    [HttpPost("subaction-preview")]
    [ProducesResponseType(typeof(SubActionPreviewResponse), StatusCodes.Status200OK)]
    public ActionResult<SubActionPreviewResponse> PreviewSubActionText([FromBody] SubActionPreviewRequest request)
    {
        var values = request.Values ?? [];
        var variables = request.Variables ?? [];
        if (values.Count > MaxPreviewValues || variables.Count > MaxPreviewVariables
            || values.Values.Any(v => v?.Length > MaxPreviewTextLength)
            || variables.Values.Any(v => v?.Length > MaxPreviewTextLength)
            || (request.Condition is { } c && (c.Left?.Length > MaxPreviewTextLength || c.Right?.Length > MaxPreviewTextLength)))
        {
            return Problem(title: "Preview too large", detail: "Too many or too long values to preview.", statusCode: StatusCodes.Status400BadRequest);
        }

        var sample = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(
            variables.Where(kv => !string.IsNullOrWhiteSpace(kv.Key)).Select(kv => KeyValuePair.Create(kv.Key, kv.Value ?? string.Empty)),
            StringComparer.OrdinalIgnoreCase);

        var resolved = values.ToDictionary(kv => kv.Key, kv => VariableReplacer.ReplaceVariables(kv.Value ?? string.Empty, sample));

        SubActionConditionPreviewDto? condition = null;
        if (request.Condition is { } cond)
        {
            if (!Enum.TryParse<ComparisonOperator>(cond.Operator, true, out var op) || !Enum.IsDefined(op))
            {
                return Problem(title: "Invalid operator", detail: $"Unknown comparison operator '{cond.Operator}'.", statusCode: StatusCodes.Status400BadRequest);
            }
            var left = VariableReplacer.ReplaceVariables(cond.Left ?? string.Empty, sample);
            var right = VariableReplacer.ReplaceVariables(cond.Right ?? string.Empty, sample);
            condition = new SubActionConditionPreviewDto(left, right, LogicIfElseHandler.Compare(left, right, op));
        }

        return Ok(new SubActionPreviewResponse(resolved, condition));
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
    [RequestSizeLimit(UploadLimits.MaxRequestBytes)]
    [ProducesResponseType(typeof(UploadedMediaFileResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UploadedMediaFileResponse>> UploadAlertMedia(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "No file uploaded", detail: "Please choose an image or video file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadAlertMediaAsync(stream, file.FileName,
            UploadLimits.ToBytes(await uploadLimits.GetMaxUploadSizeMbAsync()));
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload media file.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new UploadedMediaFileResponse(result.FileName));
    }

    [HttpPost("alert-media/upload-companion")]
    [RequestSizeLimit(UploadLimits.MaxRequestBytes)]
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
        var result = await mediaUploadService.UploadAlertCompanionAudioAsync(stream, mediaFileName, file.FileName,
            UploadLimits.ToBytes(await uploadLimits.GetMaxUploadSizeMbAsync()));
        if (!result.Success || string.IsNullOrWhiteSpace(result.FileName))
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Failed to upload companion audio.", statusCode: StatusCodes.Status400BadRequest);
        }

        var previewUrl = mediaUploadService.ResolveAlertSoundUrl(result.FileName);
        return Ok(new UploadedMediaFileResponse(result.FileName, previewUrl));
    }
}
