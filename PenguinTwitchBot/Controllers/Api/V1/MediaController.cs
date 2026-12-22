using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/media")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class MediaController(MediaUploadService mediaUploadService, IUploadLimitSettingsService uploadLimits) : ControllerBase
{
    [HttpGet("settings")]
    [ProducesResponseType(typeof(MediaSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MediaSettingsDto>> GetSettings() =>
        Ok(new MediaSettingsDto(await uploadLimits.GetMaxUploadSizeMbAsync(), UploadLimits.MaxMb));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(MediaSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MediaSettingsDto>> SaveSettings([FromBody] SaveMediaSettingsRequest? request)
    {
        if (request == null)
        {
            return Problem(title: "Invalid settings", detail: "Settings payload is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await uploadLimits.SetMaxUploadSizeMbAsync(request.MaxUploadSizeMb);
        return await GetSettings();
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MediaFileDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<MediaFileDto>> GetFiles([FromQuery] string? kind = null)
    {
        var files = mediaUploadService.GetMediaFiles();
        var filtered = kind?.Trim().ToLowerInvariant() switch
        {
            "image" => files.Where(f => f.IsImage),
            "video" => files.Where(f => f.IsVideo),
            "audio" => files.Where(f => f.IsAudio),
            "image-video" => files.Where(f => f.IsImage || f.IsVideo),
            _ => files
        };

        return Ok(filtered
            .Select(f => new MediaFileDto(
                f.FileName,
                f.BaseName,
                f.RelativeUrl,
                f.SizeBytes,
                DateTime.SpecifyKind(f.LastModified, DateTimeKind.Utc),
                f.Extension,
                f.IsImage,
                f.IsVideo,
                f.IsAudio))
            .ToList());
    }

    [HttpPost]
    [RequestSizeLimit(UploadLimits.MaxRequestBytes)]
    [ProducesResponseType(typeof(MediaUploadResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MediaUploadResponseDto>> Upload(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(title: "Missing file", detail: "Select a file to upload.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await mediaUploadService.UploadMediaAsync(stream, file.FileName,
            UploadLimits.ToBytes(await uploadLimits.GetMaxUploadSizeMbAsync()));
        if (!result.Success)
        {
            return Problem(title: "Upload failed", detail: result.ErrorMessage ?? "Upload failed.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new MediaUploadResponseDto(
            result.BaseName ?? string.Empty,
            result.FileName ?? string.Empty,
            result.RelativeUrl ?? string.Empty));
    }

    [HttpDelete("{fileName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Delete(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Problem(title: "Invalid file", detail: "File name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var deleted = mediaUploadService.DeleteMediaFile(fileName);
        if (!deleted)
        {
            return Problem(title: "Not found", detail: "Media file not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return NoContent();
    }

    [HttpGet("emotes")]
    [ProducesResponseType(typeof(Dictionary<string, string>), StatusCodes.Status200OK)]
    public async Task<ActionResult<Dictionary<string, string>>> GetEmotes()
    {
        var emoteService = HttpContext?.RequestServices.GetService<IEmoteService>();
        if (emoteService == null)
        {
            return Ok(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }

        try
        {
            var emotes = await emoteService.GetEmotesAsync();
            return Ok(emotes ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }
        catch
        {
            return Ok(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }
    }
}
