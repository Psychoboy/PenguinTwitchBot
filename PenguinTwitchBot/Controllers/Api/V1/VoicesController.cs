using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.TTS;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/voices")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class VoicesController(
    ITTSService ttsService,
    IPiperService piperService,
    IGoogleVoiceCatalogService googleCatalog,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    ITTSSettingsService ttsSettingsService,
    IViewerFeature viewerFeature,
    IDisplayNameResolver displayNames,
    ILogger<VoicesController> logger) : ControllerBase
{
    public const int MaxPreviewTextLength = 200;
    public const int MaxPronunciations = 500;
    public const int MaxPronunciationWordLength = 100;
    public const int MaxPronunciationSpokenAsLength = 200;
    private const string GoogleNotConfigured = "Google is not configured. Add a gtts.json service account key to the application folder.";
    private static readonly SemaphoreSlim RegisterLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(VoicesStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VoicesStateDto>> GetState()
    {
        var registered = await ttsService.GetRegisteredVoices();
        var userVoices = await ttsService.GetUserRegisteredVoices();
        var names = await displayNames.LoginsByUserIdsAsync(userVoices.Select(v => v.UserId));
        var threads = await ttsService.GetKokoroThreads();
        var catalog = await googleCatalog.GetAsync();
        var pronunciations = await ttsSettingsService.GetPronunciationsAsync();
        return Ok(new VoicesStateDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.TTS),
            threads,
            Environment.ProcessorCount,
            registered.Select(v => new RegisteredVoiceDto(v.Id, v.Type.ToString(), v.Name, v.LanguageCode, v.Sex.ToString())).ToList(),
            userVoices.Select(v => new UserVoiceDto(v.Id, names.Get(v.UserId, v.Username), v.UserId.Length > 0, v.Type.ToString(), v.Name, v.LanguageCode, v.Sex.ToString())).ToList(),
            new GoogleEngineStatusDto(googleCatalog.IsConfigured, catalog.Voices.Count, catalog.RefreshedUtc),
            piperService.GetCachedModels().Select(m => new PiperCachedModelDto(m.Key, m.SizeBytes)).ToList(),
            pronunciations.Select(p => new TtsPronunciationDto(p.Word, p.SpokenAs)).ToList()));
    }

    [HttpGet("library/kokoro")]
    [ProducesResponseType(typeof(IReadOnlyList<VoiceDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<VoiceDto>>> GetKokoroVoices()
    {
        var voices = await ttsService.GetAllVoices(includeGoogle: false);
        return Ok(voices.Where(v => v.Type == BaseVoice.VoiceType.Kokoro).Select(MapVoice).ToList());
    }

    [HttpGet("library/piper")]
    [ProducesResponseType(typeof(IReadOnlyList<PiperVoiceDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PiperVoiceDto>>> GetPiperVoices()
    {
        var voices = await ttsService.GetPiperVoices();
        return Ok(voices.Select(v => new PiperVoiceDto(
            v.Type.ToString(),
            v.Name,
            v.LanguageCode,
            v.Sex.ToString(),
            ttsService.IsPiperVoiceCompatible(v.Name),
            ttsService.IsPiperVoiceDownloaded(v.Name))).ToList());
    }

    [HttpGet("library/google")]
    [ProducesResponseType(typeof(GoogleVoiceCatalogDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GoogleVoiceCatalogDto>> GetGoogleVoices()
    {
        var catalog = await googleCatalog.GetAsync();
        var pronunciations = await ttsSettingsService.GetPronunciationsAsync();
        return Ok(MapCatalog(catalog));
    }

    [HttpPost("library/google/refresh")]
    [ProducesResponseType(typeof(GoogleVoiceCatalogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<GoogleVoiceCatalogDto>> RefreshGoogleVoices()
    {
        if (!googleCatalog.IsConfigured)
        {
            return Problem(title: "Google not configured", detail: GoogleNotConfigured, statusCode: StatusCodes.Status409Conflict);
        }

        try
        {
            var catalog = await googleCatalog.RefreshAsync();
            return Ok(MapCatalog(catalog));
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Google credentials could not be loaded");
            return Problem(
                title: "Refresh failed",
                detail: "The gtts.json file is not a valid Google service account key.",
                statusCode: StatusCodes.Status502BadGateway);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Refreshing Google TTS voices failed");
            return Problem(
                title: "Refresh failed",
                detail: $"Google did not return a voice list: {ex.Message}",
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpDelete("piper/models/{key}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult DeletePiperModel(string key) => piperService.DeleteModel(key) switch
    {
        PiperModelDeleteResult.Deleted => NoContent(),
        PiperModelDeleteResult.NotFound => NotFoundProblem("That Piper model is not cached."),
        PiperModelDeleteResult.InUse => Problem(
            title: "Model in use",
            detail: "The model is being used to generate speech right now. Try again in a moment.",
            statusCode: StatusCodes.Status409Conflict),
        _ => BadRequestProblem("That is not a valid Piper model name."),
    };

    [HttpPost("registered")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterVoice([FromBody] VoiceDto? request)
    {
        var parsed = ParseVoice(request?.Type, request?.Name, request?.LanguageCode, request?.Sex, out var problem);
        if (parsed is null)
        {
            return problem!;
        }

        await RegisterLock.WaitAsync();
        try
        {
            var existing = await ttsService.GetRegisteredVoices();
            if (existing.Any(v => v.Name == parsed.Name))
            {
                return Problem(
                    title: "Already active",
                    detail: $"'{parsed.Name}' is already in the voice pool.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            await ttsService.RegisterVoice(parsed);
        }
        finally
        {
            RegisterLock.Release();
        }

        return NoContent();
    }

    [HttpDelete("registered/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRegisteredVoice(Guid id)
    {
        var voice = (await ttsService.GetRegisteredVoices()).FirstOrDefault(v => v.Id == id);
        if (voice is null)
        {
            return NotFoundProblem("That voice is no longer in the pool.");
        }

        await ttsService.DeleteRegisteredVoice(voice);
        return NoContent();
    }

    [HttpPost("users")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignUserVoice([FromBody] AssignUserVoiceRequest? request)
    {
        var username = request?.Username?.Trim().TrimStart('@');
        if (string.IsNullOrEmpty(username))
        {
            return BadRequestProblem("A username is required.");
        }

        var voice = request!.Voice;
        var parsed = ParseVoice(voice?.Type, voice?.Name, voice?.LanguageCode, voice?.Sex, out var problem);
        if (parsed is null)
        {
            return problem!;
        }

        await ttsService.RegisterUserVoice(new UserRegisteredVoice
        {
            UserId = await viewerFeature.GetCurrentUserId(username) ?? string.Empty,
            Username = username,
            Type = parsed.Type,
            Name = parsed.Name,
            LanguageCode = parsed.LanguageCode,
            Sex = parsed.Sex,
        });
        return NoContent();
    }

    [HttpDelete("users/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUserVoice(Guid id)
    {
        var voice = (await ttsService.GetUserRegisteredVoices()).FirstOrDefault(v => v.Id == id);
        if (voice is null)
        {
            return NotFoundProblem("That viewer voice no longer exists.");
        }

        await ttsService.DeleteRegisteredUserVoice(voice);
        return NoContent();
    }

    [HttpPut("settings/kokoro-threads")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateKokoroThreads([FromBody] UpdateKokoroThreadsRequest? request)
    {
        var max = Environment.ProcessorCount;
        if (request is null || request.Threads < 1 || request.Threads > max)
        {
            return BadRequestProblem($"Threads must be between 1 and {max}.");
        }

        await ttsService.SetKokoroThreads(request.Threads);
        return NoContent();
    }

    [HttpPut("settings/pronunciations")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdatePronunciations([FromBody] UpdatePronunciationsRequest? request)
    {
        var entries = request?.Pronunciations ?? [];
        if (entries.Count > MaxPronunciations)
        {
            return BadRequestProblem($"At most {MaxPronunciations} pronunciations are allowed.");
        }

        var cleaned = new List<TtsPronunciation>(entries.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var word = entry?.Word?.Trim().TrimStart('@') ?? string.Empty;
            var spokenAs = entry?.SpokenAs?.Trim() ?? string.Empty;
            if (word.Length == 0 || spokenAs.Length == 0)
            {
                return BadRequestProblem("Each pronunciation needs a word and how to say it.");
            }

            if (word.Length > MaxPronunciationWordLength || spokenAs.Length > MaxPronunciationSpokenAsLength)
            {
                return BadRequestProblem($"Words are limited to {MaxPronunciationWordLength} characters and replacements to {MaxPronunciationSpokenAsLength}.");
            }

            if (!seen.Add(word))
            {
                return BadRequestProblem($"'{word}' is listed more than once.");
            }

            cleaned.Add(new TtsPronunciation(word, spokenAs));
        }

        await ttsSettingsService.SetPronunciationsAsync(cleaned);
        return NoContent();
    }

    [HttpPost("preview")]
    [ProducesResponseType(typeof(VoicePreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<VoicePreviewResponse>> Preview([FromBody] PreviewVoiceRequest? request)
    {
        if (request?.Text is { Length: > MaxPreviewTextLength })
        {
            return BadRequestProblem($"Preview text is limited to {MaxPreviewTextLength} characters.");
        }

        var parsed = ParseVoice(request?.Type, request?.Name, request?.LanguageCode, request?.Sex, out var problem);
        if (parsed is null)
        {
            return problem!;
        }

        var url = await ttsService.PreviewVoice(parsed, request!.Text);
        if (string.IsNullOrEmpty(url))
        {
            return Problem(
                title: "Preview failed",
                detail: $"Failed to generate a preview for {parsed.Name}. Check the logs for details.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return Ok(new VoicePreviewResponse(url));
    }

    [HttpDelete("preview")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public IActionResult DeletePreview([FromQuery] string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/tts/", StringComparison.Ordinal))
        {
            return BadRequestProblem("Only generated preview files can be removed.");
        }

        ttsService.DeleteTTSFile(url);
        return NoContent();
    }

    private RegisteredVoice? ParseVoice(string? typeText, string? name, string? languageCode, string? sexText, out ObjectResult? problem)
    {
        problem = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            problem = BadRequestProblem("A voice name is required.");
            return null;
        }

        if (!Enum.TryParse<BaseVoice.VoiceType>(typeText, ignoreCase: true, out var type)
            || type is not (BaseVoice.VoiceType.Kokoro or BaseVoice.VoiceType.Piper or BaseVoice.VoiceType.Google))
        {
            problem = BadRequestProblem("Voice type must be Kokoro, Piper, or Google.");
            return null;
        }

        if (!Enum.TryParse<BaseVoice.SexType>(sexText, ignoreCase: true, out var sex) || !Enum.IsDefined(sex))
        {
            sex = BaseVoice.SexType.None;
        }

        var trimmed = name.Trim();
        if (type == BaseVoice.VoiceType.Piper && !ttsService.IsPiperVoiceCompatible(trimmed))
        {
            problem = BadRequestProblem("That Piper voice model is incompatible with the Piper native engine.");
            return null;
        }

        if (type == BaseVoice.VoiceType.Google && !googleCatalog.IsConfigured)
        {
            problem = Problem(title: "Google not configured", detail: GoogleNotConfigured, statusCode: StatusCodes.Status409Conflict);
            return null;
        }

        return new RegisteredVoice
        {
            Type = type,
            Name = trimmed,
            LanguageCode = string.IsNullOrWhiteSpace(languageCode) ? null : languageCode.Trim(),
            Sex = sex,
        };
    }

    private GoogleVoiceCatalogDto MapCatalog(GoogleVoiceCatalog catalog) => new(
        googleCatalog.IsConfigured,
        catalog.RefreshedUtc,
        catalog.Voices.Select(MapVoice).ToList());

    private static VoiceDto MapVoice(BaseVoice v) => new(v.Type.ToString(), v.Name, v.LanguageCode, v.Sex.ToString());

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult NotFoundProblem(string detail) =>
        Problem(title: "Not found", detail: detail, statusCode: StatusCodes.Status404NotFound);
}
