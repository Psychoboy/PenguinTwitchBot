using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Variables;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.UfoClaw;
using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.Credits;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.Validation;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Services.Games;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionsToolsController(
    IActionManagementService actionService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IStreamTimerService streamTimerService,
    IConfiguration configuration) : ControllerBase
{
    private static readonly MinigameTriggerGroupDto GameRecordsGroup =
        new("records", "Game Records & Game Night", "New personal bests and channel records in any overlay game, and game night results");

    [HttpGet("trigger-metadata")]
    [ProducesResponseType(typeof(TriggerMetadataResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TriggerMetadataResponse>> GetTriggerMetadata()
    {
        var categories = TriggerCatalog.GetAvailableCategories(featureRuntimeCoordinator);
        var categoryDtos = categories
            .Select(c => new TriggerCategoryDto(c.Id, c.Name, c.Description, c.Order))
            .ToList();

        var itemDtos = new List<TriggerCatalogItemDto>();
        foreach (var cat in categories)
        {
            foreach (var item in TriggerCatalog.GetTriggersForCategory(cat.Id, featureRuntimeCoordinator))
            {
                itemDtos.Add(new TriggerCatalogItemDto(
                    item.Id,
                    item.Type.ToString(),
                    item.CategoryId,
                    item.CategoryName,
                    item.DisplayName,
                    item.Description,
                    item.DefaultCommandName,
                    item.DefaultCommandEventType,
                    item.TwitchEventName,
                    item.CategoryId == "minigames" ? GameDescriptorRegistry.FindByCommandName(item.DefaultCommandName)?.Id ?? GameRecordsGroup.Id : null));
            }
        }

        var twitchEvents = TwitchEventTypeInfo.GetAvailableEvents()
            .Select(e => new TwitchEventMetaDto(
                e.Name,
                e.DisplayName,
                e.Description,
                e.SupportsFiltering,
                e.FilterOptions,
                e.AvailableVariables))
            .ToList();

        var rewardTitles = new List<string>();
        var customPowerUps = new List<CustomPowerUpOptionDto>();
        var twitchService = HttpContext?.RequestServices.GetService<ITwitchService>();
        if (twitchService != null)
        {
            try
            {
                var rewards = await twitchService.GetChannelPointRewards();
                rewardTitles = rewards
                    .Select(r => r.Title?.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                    .Cast<string>()
                    .ToList();
                customPowerUps = (await twitchService.GetCustomPowerUps())
                    .OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
                    .Select(p => new CustomPowerUpOptionDto(p.Id, p.Title, p.Bits))
                    .ToList();
            }
            catch
            {
                // Graceful fallback when Twitch is offline or unauthenticated
            }
        }

        var timerNames = streamTimerService.GetTimerNames().ToList();
        if (timerNames.Count == 0) timerNames.Add("Default");

        var creditProfileNames = new List<string>();
        var creditsService = HttpContext?.RequestServices.GetService<ICreditsService>();
        if (creditsService != null)
        {
            try
            {
                var profiles = await creditsService.GetProfilesAsync();
                creditProfileNames = profiles
                    .Select(p => p.Name)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch
            {
                // Graceful fallback
            }
        }

        var fishTypes = new List<FishTypeTriggerOptionDto>();
        var fishingService = HttpContext?.RequestServices.GetService<IFishingService>();
        if (fishingService != null)
        {
            try
            {
                var fish = await fishingService.GetAllFishTypes();
                fishTypes = fish
                    .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(f => new FishTypeTriggerOptionDto(
                        f.Id,
                        f.Name,
                        f.Rarity.ToString(),
                        (f.Categories ?? []).Select(c => c.Category).Where(c => !string.IsNullOrWhiteSpace(c)).ToList()))
                    .ToList();
            }
            catch
            {
                // Graceful fallback
            }
        }

        return Ok(new TriggerMetadataResponse(
            categoryDtos,
            itemDtos,
            twitchEvents,
            rewardTitles,
            customPowerUps,
            timerNames,
            StreamTimerService.ZeroTriggerNamePrefix,
            creditProfileNames,
            ICreditsService.CompletedTriggerNamePrefix,
            fishTypes,
            Enum.GetNames<FishRarity>(),
            Enum.GetNames<EquipmentSlot>(),
            [
                nameof(FishingAttemptOutcome.LineSnapped),
                nameof(FishingAttemptOutcome.RodSnapped),
                nameof(FishingAttemptOutcome.ReelJammed),
                nameof(FishingAttemptOutcome.TackleBoxLost),
                nameof(FishingAttemptOutcome.NetBroken)
            ],
            GameDescriptorRegistry.All
                .Where(game => game.OutcomeEventTypes.Count > 0)
                .Select(game => new MinigameTriggerGroupDto(game.Id, $"{game.TriggerGroupTitle ?? game.Title} ({game.CommandLabel})", game.Description))
                .Append(GameRecordsGroup)
                .ToList(),
            await GetPrizeLabelsAsync()));
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetPrizeLabelsAsync()
    {
        var services = HttpContext?.RequestServices;
        var wheelLabels = Enumerable.Empty<string>();
        var clawLabels = Enumerable.Empty<string>();
        try
        {
            if (services?.GetService<IWheelService>() is { } wheels)
                wheelLabels = (await wheels.GetWheels()).SelectMany(w => w.Properties.Select(p => p.Label));
            if (services?.GetService<IUfoClawService>() is { } claw)
                clawLabels = (await claw.GetAsync()).Settings.PrizeSets.SelectMany(set => set.Entries.Select(e => e.Label));
        }
        catch
        {
            // Suggestions only; a label can still be typed
        }

        return new Dictionary<string, IReadOnlyList<string>>
        {
            [DefaultCommandEventTypes.WheelSpinResult] = CleanLabels(wheelLabels),
            [DefaultCommandEventTypes.UfoClawResult] = CleanLabels(clawLabels)
        };
    }

    private static List<string> CleanLabels(IEnumerable<string> labels) =>
        labels.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(l => l, StringComparer.OrdinalIgnoreCase).ToList();

    private static readonly IReadOnlyList<SubActionCategoryDto> AllSubActionCategories =
    [
        new("chat-media", SubActionCategories.ChatAndMedia, "Send chat messages, play sounds, alerts, and TTS", 1),
        new("fishing", SubActionCategories.Fishing, "Fishing minigame, tournaments, and item management", 2),
        new("logic-flow", SubActionCategories.LogicAndFlow, "Conditionals, delays, execution flow, and command toggles", 3),
        new("obs", SubActionCategories.Obs, "Configure OBS scenes, sources, audio, and more", 4),
        new("overlay-timer", SubActionCategories.OverlayTimer, "Control and adjust on-screen overlay timers", 5),
        new("credits", SubActionCategories.Credits, "Roll, pause, stop, mark checkpoints, and add entries to Stream Credits", 6),
        new("points-rewards", SubActionCategories.PointsAndRewards, "Points balance, gifts, and Twitch channel point rewards", 6),
        new("raffles", SubActionCategories.Raffles, "Start, enter, manage, and conclude chat raffles", 7),
        new("twitch-viewers", SubActionCategories.TwitchAndViewers, "Stream uptime, follow age, viewer actions, and giveaways", 8),
        new("variables-utilities", SubActionCategories.VariablesAndUtilities, "Variables, counters, random numbers, APIs, and file output", 9),
        new("ai", SubActionCategories.Ai, "Generate AI responses and custom prompts with OpenAI", 10),
        new("minigames", SubActionCategories.Minigames, "Parachute, Plinko, Balloon, Golf, Racing, Platforms Roulette, Starship, UFO Claw, and timed game sessions", 11)
    ];

    private static readonly IReadOnlyList<MinigameGroupDto> AllMinigameGroups =
    [
        new(MinigameGroups.Parachute, "Parachute Drop (!drop)", "Drop players, spawn droplets, fire sky rockets, or start/stop timed sessions"),
        new(MinigameGroups.Plinko, "Plinko Bounce (!plinko)", "Drop Plinko chips through the pegboard or start/stop timed sessions"),
        new(MinigameGroups.Balloon, "Balloon Ascent (!balloon)", "Launch viewer balloons, spawn sky hazards, or start/stop timed sessions"),
        new(MinigameGroups.Golf, "Golf - Chip & Putt (!golf)", "Take golf shots onto the green or start/stop timed sessions"),
        new(MinigameGroups.Racing, "Racing & Destruction Derby (!race)", "Join race or solo time trial, open race lobbies (Grand Prix, Elimination, Derby), or stop sessions"),
        new(MinigameGroups.Platform, "Platforms Roulette (!platform)", "Join a round, or start/stop Platforms Roulette rounds"),
        new(MinigameGroups.Starship, "Starship Expedition (!expedition)", "Start/stop cooperative starship voyages or show overlay status/event widgets"),
        new(MinigameGroups.UfoClaw, "UFO Claw Machine (!claw)", "Trigger claw grabs, open/close viewer queues, show/hide overlay, or reset winners"),
        new(MinigameGroups.AllMinigames, "All Minigames (Global Control)", "Stop all active overlay minigame sessions and clear session queues at once")
    ];

    private static readonly IReadOnlyList<UfoClawPresetDto> AllUfoClawPresets =
    [
        new("grab", "Grab from Current Pool", "Trigger the UFO claw to grab a random prize or viewer from the active pool"),
        new("open", "Open Viewer Entries", "Open the UFO claw entry queue for viewers to join"),
        new("close", "Close Viewer Entries", "Close the UFO claw entry queue to new viewers"),
        new("show", "Show Overlay Pool", "Display a specific prize set or viewer entry pool on the overlay"),
        new("hide", "Hide Overlay", "Hide the UFO claw machine from the overlay"),
        new("reset", "Reset Removed Winners", "Restore previously grabbed items/winners back into the pool")
    ];

    [HttpGet("subaction-catalog")]
    [ProducesResponseType(typeof(SubActionCatalogResponse), StatusCodes.Status200OK)]
    public ActionResult<SubActionCatalogResponse> GetSubActionCatalog()
    {
        var items = SubActionRegistry.Metadata.Values
            .Where(m => m.EnumValue != SubActionTypes.None)
            .Select(m => new SubActionCatalogItemDto(
                m.EnumValue.ToString(),
                m.DisplayName,
                m.Description,
                m.Category,
                m.MinigameGroup,
                m.Icon,
                m.IsHiddenFromPicker,
                SubActionFeatureGate.IsAvailable(m.EnumValue, featureRuntimeCoordinator)))
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var availableCategories = AllSubActionCategories
            .Where(cat => items.Any(i => i.IsAvailable && !i.IsHiddenFromPicker && string.Equals(i.Category, cat.Name, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(cat => cat.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Ok(new SubActionCatalogResponse(
            availableCategories,
            items,
            AllMinigameGroups,
            AllUfoClawPresets));
    }

    [HttpPost("available-variables")]
    [ProducesResponseType(typeof(IReadOnlyList<AvailableVariableDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AvailableVariableDto>>> GetAvailableVariables([FromBody] AvailableVariablesRequest request)
    {
        var resolver = HttpContext?.RequestServices.GetService<IActionVariableResolver>();
        if (resolver == null) return Ok(Array.Empty<AvailableVariableDto>());

        ActionType? action = null;
        if (request.ActionId.HasValue && request.ActionId.Value != Guid.Empty)
        {
            action = await actionService.GetActionByIdAsync(request.ActionId.Value);
        }

        IEnumerable<TriggerType>? triggers = request.Triggers != null
            ? request.Triggers
                .Where(t => t is not null && Enum.TryParse<TriggerTypes>(t.Type, true, out _))
                .Select(t => new TriggerType
                {
                    Id = Guid.Empty,
                    Name = string.IsNullOrWhiteSpace(t.Name) ? t.Type : t.Name.Trim(),
                    Type = Enum.Parse<TriggerTypes>(t.Type, true),
                    Configuration = t.Configuration ?? string.Empty,
                    Enabled = t.Enabled,
                    TimerGroupId = t.TimerGroupId,
                    CommandId = t.CommandId,
                    DefaultCommandId = t.DefaultCommandId,
                    KeywordId = t.KeywordId,
                })
                .ToList()
            : action?.Triggers;

        IEnumerable<SubActionType>? previousSubActions = request.PreviousSubActions != null
            ? ActionsAdminController.MapIncomingSubActions(request.PreviousSubActions)
            : (request.IsCatchSubAction ? action?.CatchSubActions : action?.SubActions);

        var variables = await resolver.ResolveVariablesAsync(
            action?.Id ?? request.ActionId,
            triggers,
            previousSubActions,
            request.IsCatchSubAction);

        return Ok((variables ?? [])
            .Select(v => new AvailableVariableDto(v.Name, v.Category, v.Description, v.Source, v.ExampleValue))
            .ToList());
    }

    [HttpPost("validate")]
    [ProducesResponseType(typeof(ValidationSummaryResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ValidationSummaryResponse>> ValidateActions()
    {
        var validationService = HttpContext?.RequestServices.GetService<IValidationService>();
        if (validationService == null)
        {
            return Ok(new ValidationSummaryResponse(false, 0, 0, DateTime.UtcNow, []));
        }

        var result = await validationService.ValidateTriggersAndSubActionsAsync();
        var issues = result.Issues
            .Where(i => !i.Ignored && i.Severity != ValidationSeverity.Info)
            .OrderBy(i => i.Severity)
            .Select(i => new ValidationIssueDto(
                i.Severity.ToString(),
                i.EntityName,
                i.Message,
                i.RelatedActionName))
            .ToList();

        return Ok(new ValidationSummaryResponse(
            result.HasIssues,
            result.ErrorCount,
            result.WarningCount,
            DateTime.SpecifyKind(result.ValidationDate, DateTimeKind.Utc),
            issues));
    }

    [HttpGet("{id:guid}/api-info")]
    [ProducesResponseType(typeof(ActionApiInfoResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActionApiInfoResponse>> GetActionApiInfo(Guid id)
    {
        var action = await actionService.GetActionByIdAsync(id);
        if (action == null) return NotFound();

        var isStreamer = User.IsInRole("Streamer");
        var webAuth = configuration["webauth"];
        return Ok(new ActionApiInfoResponse(
            action.Id,
            action.Name,
            isStreamer,
            !string.IsNullOrWhiteSpace(webAuth),
            isStreamer ? webAuth : null));
    }
}
