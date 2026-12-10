using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Pages.PointGameSettings;
using PenguinTwitchBot.Pages.PointGameSettings.Providers;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record SettingsProviderSummaryDto(
    string Id,
    string Group,
    string Title,
    string? Description,
    string FeatureKey,
    bool FeatureEnabled);

public sealed record SettingsProviderDto(
    string Id,
    string Group,
    string Title,
    string? Description,
    string FeatureKey,
    bool FeatureEnabled,
    string? PointsGameName,
    IReadOnlyList<RafflePointTypeOptionDto> PointTypes,
    Guid? SelectedPointTypeId,
    IReadOnlyList<ChatGameSettingSectionDto> Sections,
    Dictionary<string, object?> Values);

public sealed record SaveSettingsProviderRequest(
    Dictionary<string, JsonElement>? Values,
    Guid? PointTypeId);

[ApiController]
[Route("api/v1/admin/settings-providers")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class SettingsProvidersController(
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IPointsSystem pointsSystem,
    IServiceProvider serviceProvider) : ControllerBase
{
    public const string LoyaltyGroup = "loyalty";
    public const string ActivitiesGroup = "activities";

    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    internal sealed record Registration(string Id, string Group, string FeatureKey, Func<IGameSettingsFormProvider> Create);

    internal static readonly IReadOnlyList<Registration> Registrations =
    [
        new("twitch-events", LoyaltyGroup, FeatureKeys.TwitchEventsBonus, () => new TwitchEventBonusSettingsProvider()),
        new("bonus-tickets", LoyaltyGroup, FeatureKeys.BonusTickets, () => new BonusTicketsSettingsProvider()),
        new("add-active", ActivitiesGroup, FeatureKeys.AddActive, () => new AddActiveSettingsProvider()),
        new("mod-spam", ActivitiesGroup, FeatureKeys.ModSpam, () => new ModSpamSettingsProvider()),
    ];

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SettingsProviderSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<SettingsProviderSummaryDto>> GetAll([FromQuery] string? group = null)
    {
        if (group is not null && group != LoyaltyGroup && group != ActivitiesGroup)
        {
            return Problem(title: "Invalid request", detail: "Group must be loyalty or activities.", statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(Registrations
            .Where(r => group is null || r.Group == group)
            .Select(r =>
            {
                var provider = r.Create();
                return new SettingsProviderSummaryDto(
                    r.Id,
                    r.Group,
                    provider.DisplayName,
                    provider.Description,
                    r.FeatureKey,
                    featureRuntimeCoordinator.IsEnabled(r.FeatureKey));
            })
            .ToList());
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(SettingsProviderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SettingsProviderDto>> Get(string id)
    {
        var registration = Find(id);
        if (registration is null) return NotFoundProblem(id);

        var provider = registration.Create();
        var values = await provider.LoadAsync(serviceProvider);
        List<RafflePointTypeOptionDto> pointTypes = [];
        Guid? selectedPointTypeId = null;
        if (provider.PointsGameName != null)
        {
            pointTypes = (await pointsSystem.GetPointTypes())
                .OrderBy(pt => pt.Name, StringComparer.OrdinalIgnoreCase)
                .Select(pt => new RafflePointTypeOptionDto(pt.Id, pt.Name))
                .ToList();
            var assigned = await pointsSystem.GetPointTypeForGame(provider.PointsGameName);
            selectedPointTypeId = pointTypes.Any(pt => pt.Id == assigned?.Id) ? assigned!.Id : null;
        }

        var sections = provider.GetSections()
            .Select(s => new ChatGameSettingSectionDto(
                s.Title,
                s.Description,
                s.Columns,
                s.Fields.Select(f => new ChatGameSettingFieldDto(
                    f.Key,
                    f.Label,
                    f.FieldType.ToString(),
                    f.HelperText,
                    f.Min is int mi ? mi : f.Min is double md ? md : null,
                    f.Max is int ma ? ma : f.Max is double mda ? mda : null,
                    f.Required)).ToList()))
            .ToList();

        return Ok(new SettingsProviderDto(
            registration.Id,
            registration.Group,
            provider.DisplayName,
            provider.Description,
            registration.FeatureKey,
            featureRuntimeCoordinator.IsEnabled(registration.FeatureKey),
            provider.PointsGameName,
            pointTypes,
            selectedPointTypeId,
            sections,
            values));
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save(string id, [FromBody] SaveSettingsProviderRequest? request)
    {
        var registration = Find(id);
        if (registration is null) return NotFoundProblem(id);
        if (request?.Values is null)
        {
            return Problem(title: "Invalid request", detail: "Setting values are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var provider = registration.Create();
        var coerced = GamesHubController.CoerceProviderValues(provider, request.Values);
        var validationError = GamesHubController.ValidateProviderRanges(provider, coerced) ?? provider.Validate(coerced);
        if (!string.IsNullOrWhiteSpace(validationError))
        {
            return Problem(title: "Validation failed", detail: validationError, statusCode: StatusCodes.Status400BadRequest);
        }

        Guid? pointTypeId = null;
        if (provider.PointsGameName != null && request.PointTypeId is { } requested && requested != Guid.Empty)
        {
            if (await pointsSystem.GetPointTypeById(requested) is null)
            {
                return Problem(title: "Invalid request", detail: "The selected point type no longer exists.", statusCode: StatusCodes.Status400BadRequest);
            }
            pointTypeId = requested;
        }

        await WriteLock.WaitAsync();
        try
        {
            await provider.SaveAsync(serviceProvider, coerced);
            if (pointTypeId is { } selected)
            {
                await pointsSystem.SetPointTypeForGame(provider.PointsGameName!, selected);
            }
        }
        finally
        {
            WriteLock.Release();
        }

        return NoContent();
    }

    private static Registration? Find(string id) =>
        Registrations.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));

    private ObjectResult NotFoundProblem(string id) =>
        Problem(title: "Not found", detail: $"Settings '{id}' were not found.", statusCode: StatusCodes.Status404NotFound);
}
