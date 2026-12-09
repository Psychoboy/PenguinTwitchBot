using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Variables;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.Credits;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.Validation;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.DatabaseTools;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using PenguinTwitchBot.Models.Actions;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record TriggerCategoryDto(
    string Id,
    string Name,
    string Description,
    int Order);

public sealed record TriggerCatalogItemDto(
    string Id,
    string Type,
    string CategoryId,
    string CategoryName,
    string DisplayName,
    string Description,
    string? DefaultCommandName,
    string? DefaultCommandEventType,
    string? TwitchEventName);

public sealed record TwitchEventMetaDto(
    string Name,
    string DisplayName,
    string Description,
    bool SupportsFiltering,
    IReadOnlyList<string> FilterOptions,
    IReadOnlyList<string> AvailableVariables);

public sealed record FishTypeTriggerOptionDto(
    Guid Id,
    string Name,
    string Rarity,
    IReadOnlyList<string> Categories);

public sealed record TriggerMetadataResponse(
    IReadOnlyList<TriggerCategoryDto> Categories,
    IReadOnlyList<TriggerCatalogItemDto> Items,
    IReadOnlyList<TwitchEventMetaDto> TwitchEvents,
    IReadOnlyList<string> ChannelPointRewards,
    IReadOnlyList<string> StreamTimerNames,
    string StreamTimerZeroPrefix,
    IReadOnlyList<string> CreditProfileNames,
    string CreditsCompletedPrefix,
    IReadOnlyList<FishTypeTriggerOptionDto> FishTypes,
    IReadOnlyList<string> FishRarities,
    IReadOnlyList<string> EquipmentSlots,
    IReadOnlyList<string> AccidentTypes);

public sealed record AvailableVariablesRequest(
    Guid? ActionId,
    bool IsCatchSubAction = false,
    List<SaveTriggerRequest>? Triggers = null,
    List<SaveSubActionRequest>? PreviousSubActions = null);

public sealed record SubActionCategoryDto(
    string Id,
    string Name,
    string Description,
    int Order);

public sealed record SubActionCatalogItemDto(
    string Type,
    string DisplayName,
    string Description,
    string Category,
    string? MinigameGroup,
    string Icon,
    bool IsHiddenFromPicker,
    bool IsAvailable);

public sealed record MinigameGroupDto(
    string GroupKey,
    string Title,
    string Description);

public sealed record UfoClawPresetDto(
    string Operation,
    string Title,
    string Description);

public sealed record SubActionCatalogResponse(
    IReadOnlyList<SubActionCategoryDto> Categories,
    IReadOnlyList<SubActionCatalogItemDto> Items,
    IReadOnlyList<MinigameGroupDto> MinigameGroups,
    IReadOnlyList<UfoClawPresetDto> UfoClawPresets);

public sealed record AvailableVariableDto(
    string Name,
    string Category,
    string Description,
    string Source,
    string? ExampleValue);

public sealed record ValidationIssueDto(
    string Severity,
    string EntityName,
    string Message,
    string? RelatedActionName);

public sealed record ValidationSummaryResponse(
    bool HasIssues,
    int ErrorCount,
    int WarningCount,
    DateTime ValidationDateUtc,
    IReadOnlyList<ValidationIssueDto> Issues);

public sealed record ActionApiInfoResponse(
    Guid ActionId,
    string ActionName,
    bool IsStreamer,
    bool HasWebAuth,
    string? WebAuth);

public sealed record ExportPackageRequest(
    string Scope,
    Guid? SelectedActionId = null,
    string? SelectedGroup = null,
    bool IncludeTriggers = true,
    bool IncludeQueueName = true,
    bool IncludeGroup = true);

public sealed record ExportPackageResponse(
    string FileName,
    string Json,
    int ActionCount);

public sealed record ImportResourcePlanDto(
    string Key,
    string ResourceType,
    string SourceName,
    string DisplayTypeLabel,
    int UsageCount,
    bool HasExisting,
    bool CanCreate,
    string DefaultResolution,
    string SuggestedTargetName,
    string MissingMessage);

public sealed record ImportPreviewRequest(string Json);

public sealed record ImportPreviewResponse(
    int ActionCount,
    DateTime ExportedAtUtc,
    bool FileHasTriggers,
    bool FileHasQueueNames,
    bool FileHasGroups,
    IReadOnlyList<ImportResourcePlanDto> ResourcePlans);

public sealed record ImportResourceDecisionDto(
    string ResourceType,
    string SourceName,
    string Resolution,
    string? TargetName);

public sealed record ImportExecuteRequest(
    string Json,
    bool ImportTriggers,
    bool UseFileQueueName,
    string OverrideQueueName,
    bool UseFileGroup,
    string OverrideGroup,
    List<ImportResourceDecisionDto>? Decisions = null);

public sealed record ImportExecuteResponse(
    int ImportedCount,
    int RelinkCount,
    IReadOnlyList<string> Errors);

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionsToolsController(
    IActionManagementService actionService,
    IActionCommandService actionCommandService,
    IActionKeywordService keywordService,
    IAutoTimers autoTimers,
    ICommandHandler commandHandler,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IStreamTimerService streamTimerService,
    IConfiguration configuration) : ControllerBase
{
    private static readonly JsonSerializerOptions PackageJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = new SubActionTypeResolver()
    };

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
                    item.TwitchEventName));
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
            ]));
    }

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
        new("minigames", SubActionCategories.Minigames, "Parachute, Plinko, Balloon, Curling, Golf, Racing, Starship, UFO Claw, and timed game sessions", 11)
    ];

    private static readonly IReadOnlyList<MinigameGroupDto> AllMinigameGroups =
    [
        new(MinigameGroups.Parachute, "Parachute Drop (!drop)", "Drop players, spawn droplets, fire sky rockets, or start/stop timed sessions"),
        new(MinigameGroups.Plinko, "Plinko Bounce (!plinko)", "Drop Plinko chips through the pegboard or start/stop timed sessions"),
        new(MinigameGroups.Balloon, "Balloon Ascent (!balloon)", "Launch viewer balloons, spawn sky hazards, or start/stop timed sessions"),
        new(MinigameGroups.Curling, "Curling / Shuffleboard (!curl)", "Throw curling stones down the ice sheet or start/stop timed sessions"),
        new(MinigameGroups.Golf, "Golf - Chip & Putt (!golf)", "Take golf shots onto the green or start/stop timed sessions"),
        new(MinigameGroups.Racing, "Racing & Destruction Derby (!race)", "Join race or solo time trial, open race lobbies (Grand Prix, Elimination, Derby), or stop sessions"),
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
                .Where(t => Enum.TryParse<TriggerTypes>(t.Type, true, out _))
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

    [HttpPost("export-package")]
    [ProducesResponseType(typeof(ExportPackageResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ExportPackageResponse>> ExportPackage([FromBody] ExportPackageRequest request)
    {
        var all = await actionService.GetAllActionsAsync();
        var scope = request.Scope?.Trim() ?? string.Empty;
        List<ActionType> selected;
        if (scope.Equals("AllActions", StringComparison.OrdinalIgnoreCase))
        {
            selected = all;
        }
        else if (scope.Equals("SelectedAction", StringComparison.OrdinalIgnoreCase))
        {
            if (!request.SelectedActionId.HasValue || request.SelectedActionId.Value == Guid.Empty)
            {
                return Problem(title: "Action required", detail: "SelectedAction scope requires SelectedActionId.", statusCode: StatusCodes.Status400BadRequest);
            }
            selected = all.Where(a => a.Id == request.SelectedActionId.Value).ToList();
        }
        else if (scope.Equals("SelectedGroup", StringComparison.OrdinalIgnoreCase))
        {
            if (request.SelectedGroup == null)
            {
                return Problem(title: "Group required", detail: "SelectedGroup scope requires SelectedGroup.", statusCode: StatusCodes.Status400BadRequest);
            }
            if (request.SelectedGroup == "__UNGROUPED__" || string.IsNullOrWhiteSpace(request.SelectedGroup))
            {
                selected = all.Where(a => string.IsNullOrWhiteSpace(a.Group)).ToList();
            }
            else
            {
                var grp = request.SelectedGroup.Trim();
                selected = all.Where(a => (a.Group ?? string.Empty).Trim().Equals(grp, StringComparison.OrdinalIgnoreCase)).ToList();
            }
        }
        else
        {
            return Problem(title: "Invalid scope", detail: $"Unknown export scope '{request.Scope}'. Expected AllActions, SelectedAction, or SelectedGroup.", statusCode: StatusCodes.Status400BadRequest);
        }

        Dictionary<Guid, ActionCommand> commandById = new();
        Dictionary<Guid, ActionKeyword> keywordById = new();
        Dictionary<Guid, TimerGroup> timerGroupById = new();
        if (request.IncludeTriggers)
        {
            commandById = (await actionCommandService.GetAllAsync()).Where(c => c.Id != Guid.Empty).ToDictionary(c => c.Id);
            keywordById = (await keywordService.GetAllAsync()).Where(k => k.Id != Guid.Empty).ToDictionary(k => k.Id);
            timerGroupById = (await autoTimers.GetTimerGroupsAsync()).Where(t => t.Id != Guid.Empty).ToDictionary(t => t.Id);
        }

        var package = new ActionsImportExportPackage
        {
            ExportedAt = DateTime.UtcNow,
            IncludesTriggers = request.IncludeTriggers,
            Actions = selected.Select(a => new ActionImportExportDto
            {
                Id = a.Id,
                Name = a.Name,
                Group = request.IncludeGroup ? a.Group : null,
                Enabled = a.Enabled,
                RandomAction = a.RandomAction,
                ConcurrentAction = a.ConcurrentAction,
                OnlineOnly = a.OnlineOnly,
                QueueName = request.IncludeQueueName ? a.QueueName : null,
                SubActions = (a.SubActions ?? []).OrderBy(s => s.Index).ToList(),
                CatchSubActions = (a.CatchSubActions ?? []).OrderBy(s => s.Index).ToList(),
                Triggers = request.IncludeTriggers
                    ? (a.Triggers ?? []).Select(t => BuildPortableTrigger(t, commandById, keywordById, timerGroupById)).ToList()
                    : []
            }).ToList()
        };

        var json = JsonSerializer.Serialize(package, PackageJsonOptions);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var fileName = scope switch
        {
            "SelectedAction" => $"Action_{SanitizeFileName(selected.FirstOrDefault()?.Name)}_{stamp}.json",
            "SelectedGroup" => $"ActionGroup_{SanitizeFileName(request.SelectedGroup)}_{stamp}.json",
            _ => $"Actions_{stamp}.json"
        };

        return Ok(new ExportPackageResponse(fileName, json, selected.Count));
    }

    [HttpPost("import-preview")]
    [ProducesResponseType(typeof(ImportPreviewResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ImportPreviewResponse>> PreviewImport([FromBody] ImportPreviewRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Json))
        {
            return Problem(title: "JSON required", detail: "Select or paste an exported actions JSON file.", statusCode: StatusCodes.Status400BadRequest);
        }

        ActionsImportExportPackage? package;
        try
        {
            package = JsonSerializer.Deserialize<ActionsImportExportPackage>(request.Json, PackageJsonOptions);
        }
        catch (Exception ex)
        {
            return Problem(title: "Invalid package", detail: $"Error reading package: {ex.Message}", statusCode: StatusCodes.Status400BadRequest);
        }

        if (package?.Actions == null || package.Actions.Count == 0)
        {
            return Problem(title: "Empty package", detail: "Failed to parse the package. Make sure it is a valid actions export.", statusCode: StatusCodes.Status400BadRequest);
        }

        var nullPreviewIdx = package.Actions.FindIndex(a => a == null);
        if (nullPreviewIdx >= 0)
        {
            return Problem(title: "Invalid package", detail: $"Action entry #{nullPreviewIdx + 1} is null.", statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = await LoadExistingResourcesAsync();
        var plans = BuildResourcePlans(package, existing);

        var fileHasTriggers = package.IncludesTriggers ?? package.Actions.Any(a => a.Triggers?.Count > 0);
        var fileHasQueueNames = package.Actions.Any(a => !string.IsNullOrWhiteSpace(a.QueueName));
        var fileHasGroups = package.Actions.Any(a => a.Group != null);

        return Ok(new ImportPreviewResponse(
            package.Actions.Count,
            DateTime.SpecifyKind(package.ExportedAt, DateTimeKind.Utc),
            fileHasTriggers,
            fileHasQueueNames,
            fileHasGroups,
            plans));
    }

    [HttpPost("import-execute")]
    [ProducesResponseType(typeof(ImportExecuteResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ImportExecuteResponse>> ExecuteImport([FromBody] ImportExecuteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Json))
        {
            return Problem(title: "JSON required", detail: "Select or paste an exported actions JSON file.", statusCode: StatusCodes.Status400BadRequest);
        }

        ActionsImportExportPackage? package;
        try
        {
            package = JsonSerializer.Deserialize<ActionsImportExportPackage>(request.Json, PackageJsonOptions);
        }
        catch (Exception ex)
        {
            return Problem(title: "Invalid package", detail: $"Error reading package: {ex.Message}", statusCode: StatusCodes.Status400BadRequest);
        }

        if (package?.Actions == null || package.Actions.Count == 0)
        {
            return Problem(title: "Empty package", detail: "No actions found in package.", statusCode: StatusCodes.Status400BadRequest);
        }

        var nullExecIdx = package.Actions.FindIndex(a => a == null);
        if (nullExecIdx >= 0)
        {
            return Problem(title: "Invalid package", detail: $"Action entry #{nullExecIdx + 1} is null.", statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = await LoadExistingResourcesAsync();
        var decisionsByKey = (request.Decisions ?? [])
            .ToDictionary(
                d => $"{d.ResourceType}:{d.SourceName.Trim()}",
                d => d,
                StringComparer.OrdinalIgnoreCase);

        var errors = new List<string>();
        var resolvedCommands = new Dictionary<string, ActionCommand>(StringComparer.OrdinalIgnoreCase);
        var resolvedKeywords = new Dictionary<string, ActionKeyword>(StringComparer.OrdinalIgnoreCase);
        var resolvedTimerGroups = new Dictionary<string, TimerGroup>(StringComparer.OrdinalIgnoreCase);
        var resolvedDefaultCommands = new Dictionary<string, DefaultCommand>(StringComparer.OrdinalIgnoreCase);

        var fileHasTriggers = package.IncludesTriggers ?? package.Actions.Any(a => a.Triggers?.Count > 0);
        var fileHasQueueNames = package.Actions.Any(a => !string.IsNullOrWhiteSpace(a.QueueName));
        var fileHasGroups = package.Actions.Any(a => a.Group != null);

        if (request.ImportTriggers && fileHasTriggers)
        {
            var plans = BuildResourcePlans(package, existing);
            var triggerDefs = CollectTriggerDefinitions(package);

            foreach (var plan in plans)
            {
                decisionsByKey.TryGetValue(plan.Key, out var decision);
                var resolution = decision?.Resolution ?? plan.DefaultResolution;
                var targetName = string.IsNullOrWhiteSpace(decision?.TargetName) ? plan.SuggestedTargetName : decision!.TargetName.Trim();

                try
                {
                    if (plan.ResourceType == "Command")
                    {
                        if (resolution.Equals("UseExisting", StringComparison.OrdinalIgnoreCase))
                        {
                            if (plan.HasExisting && existing.Commands.TryGetValue(plan.SourceName, out var existingCmd))
                            {
                                resolvedCommands[plan.SourceName] = existingCmd;
                            }
                            else
                            {
                                return Problem(
                                    title: "Command no longer exists",
                                    detail: $"Command '!{plan.SourceName}' was selected as UseExisting, but it does not exist. Re-run preview or choose CreateNew.",
                                    statusCode: StatusCodes.Status409Conflict);
                            }
                        }
                        else
                        {
                            var def = triggerDefs.Commands.TryGetValue(plan.SourceName, out var found)
                                ? found
                                : new ActionCommandImportExportDto { CommandName = plan.SourceName };
                            var created = await actionCommandService.AddAsync(def.ToCommand(targetName));
                            existing.Commands[created.CommandName] = created;
                            resolvedCommands[plan.SourceName] = created;
                        }
                    }
                    else if (plan.ResourceType == "Keyword")
                    {
                        if (plan.HasExisting && resolution.Equals("UseExisting", StringComparison.OrdinalIgnoreCase) &&
                            existing.Keywords.TryGetValue(plan.SourceName, out var existingKw))
                        {
                            resolvedKeywords[plan.SourceName] = existingKw;
                        }
                        else if (triggerDefs.Keywords.TryGetValue(plan.SourceName, out var kwDef))
                        {
                            var created = await keywordService.AddAsync(kwDef.ToKeyword(targetName));
                            existing.Keywords[created.CommandName] = created;
                            resolvedKeywords[plan.SourceName] = created;
                        }
                        else
                        {
                            errors.Add(plan.MissingMessage);
                        }
                    }
                    else if (plan.ResourceType == "TimerGroup")
                    {
                        if (plan.HasExisting && resolution.Equals("UseExisting", StringComparison.OrdinalIgnoreCase) &&
                            existing.TimerGroups.TryGetValue(plan.SourceName, out var existingTg))
                        {
                            resolvedTimerGroups[plan.SourceName] = existingTg;
                        }
                        else if (triggerDefs.TimerGroups.TryGetValue(plan.SourceName, out var tgDef))
                        {
                            var created = tgDef.ToTimerGroup(targetName);
                            await autoTimers.AddTimerGroup(created);
                            existing.TimerGroups[created.Name] = created;
                            resolvedTimerGroups[plan.SourceName] = created;
                        }
                        else
                        {
                            errors.Add(plan.MissingMessage);
                        }
                    }
                    else if (plan.ResourceType == "DefaultCommand")
                    {
                        if (existing.DefaultCommands.TryGetValue(plan.SourceName, out var existingDc))
                        {
                            resolvedDefaultCommands[plan.SourceName] = existingDc;
                        }
                        else
                        {
                            errors.Add(plan.MissingMessage);
                        }
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Failed to resolve {plan.DisplayTypeLabel} '{plan.SourceName}': {ex.Message}");
                }
            }
        }

        var importedActions = new List<ActionType>();
        var oldToNewIdMap = new Dictionary<Guid, Guid>();
        var importedCount = 0;

        foreach (var dto in package.Actions)
        {
            try
            {
                var existingAction = dto.Id == Guid.Empty ? null : await actionService.GetActionByIdAsync(dto.Id);
                var shouldImportTriggers = request.ImportTriggers && fileHasTriggers;
                var triggers = new List<TriggerType>();
                var unresolvedTriggerError = false;
                if (shouldImportTriggers)
                {
                    foreach (var tr in dto.Triggers ?? [])
                    {
                        var built = BuildImportedTrigger(tr, resolvedCommands, resolvedKeywords, resolvedTimerGroups, resolvedDefaultCommands);
                        if (built != null)
                        {
                            triggers.Add(built);
                        }
                        else if (tr.Type == TriggerTypes.DefaultCommand)
                        {
                            unresolvedTriggerError = true;
                            errors.Add($"Skipped '{dto.Name}': default command trigger '{tr.Name ?? "(unnamed)"}' has no usable definition or target default command.");
                        }
                    }
                }

                if (unresolvedTriggerError)
                {
                    continue;
                }

                var queueName = request.UseFileQueueName && fileHasQueueNames && !string.IsNullOrWhiteSpace(dto.QueueName)
                    ? dto.QueueName.Trim()
                    : (string.IsNullOrWhiteSpace(request.OverrideQueueName) ? "Default" : request.OverrideQueueName.Trim());

                var groupName = existingAction != null && !fileHasGroups && string.IsNullOrWhiteSpace(request.OverrideGroup)
                    ? existingAction.Group
                    : (request.UseFileGroup && fileHasGroups ? (dto.Group ?? string.Empty) : (request.OverrideGroup ?? string.Empty).Trim());

                var action = new ActionType
                {
                    Id = dto.Id == Guid.Empty ? Guid.CreateVersion7() : dto.Id,
                    Name = string.IsNullOrWhiteSpace(dto.Name) ? $"Imported Action {importedCount + 1}" : dto.Name.Trim(),
                    Group = groupName,
                    Enabled = dto.Enabled,
                    RandomAction = dto.RandomAction,
                    ConcurrentAction = dto.ConcurrentAction,
                    OnlineOnly = dto.OnlineOnly,
                    QueueName = queueName,
                    SubActions = NormalizeSubActions(dto.SubActions ?? [], resolvedCommands),
                    CatchSubActions = NormalizeSubActions(dto.CatchSubActions ?? [], resolvedCommands),
                    Triggers = shouldImportTriggers ? triggers : (existingAction?.Triggers ?? [])
                };

                var saved = existingAction == null
                    ? await actionService.CreateActionAsync(action)
                    : await actionService.UpdateActionAsync(action);
                importedActions.Add(saved);
                if (dto.Id != Guid.Empty)
                {
                    oldToNewIdMap[dto.Id] = saved.Id;
                }
                importedCount++;
            }
            catch (Exception ex)
            {
                errors.Add($"Failed to import '{dto.Name}': {ex.Message}");
            }
        }

        // Relink ExecuteAction references when IDs changed or match by unique name
        var relinkCount = 0;
        try
        {
            var allActions = await actionService.GetAllActionsAsync();
            var actionsByName = allActions
                .Where(a => !string.IsNullOrWhiteSpace(a.Name))
                .GroupBy(a => a.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Select(a => a.Id).ToList(), StringComparer.OrdinalIgnoreCase);

            foreach (var action in importedActions)
            {
                try
                {
                    var localRelinks = 0;
                    var changed = RelinkSubActions(action.SubActions, oldToNewIdMap, actionsByName, action.Name, errors, ref localRelinks)
                        | RelinkSubActions(action.CatchSubActions, oldToNewIdMap, actionsByName, action.Name, errors, ref localRelinks);
                    if (changed)
                    {
                        await actionService.UpdateActionAsync(action);
                        relinkCount += localRelinks;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Failed to relink imported action '{action.Name}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to relink imported action references: {ex.Message}");
        }

        return Ok(new ImportExecuteResponse(importedCount, relinkCount, errors));
    }

    private static TriggerImportExportDto BuildPortableTrigger(
        TriggerType t,
        Dictionary<Guid, ActionCommand> commandById,
        Dictionary<Guid, ActionKeyword> keywordById,
        Dictionary<Guid, TimerGroup> timerGroupById)
    {
        ActionCommandImportExportDto? commandDef = null;
        ActionKeywordImportExportDto? keywordDef = null;
        TimerGroupImportExportDto? timerGroupDef = null;
        DefaultCommandTriggerImportExportDto? defaultCommandDef = null;

        if (t.Type == TriggerTypes.Command)
        {
            var fallback = ActionImportExportParsingHelper.ExtractStringValue(t.Configuration, "CommandName") ?? t.Name.TrimStart('!');
            commandDef = t.CommandId.HasValue && commandById.TryGetValue(t.CommandId.Value, out var cmd)
                ? ActionCommandImportExportDto.FromCommand(cmd)
                : string.IsNullOrWhiteSpace(fallback) ? null : new ActionCommandImportExportDto { CommandName = fallback };
        }
        else if (t.Type == TriggerTypes.Keyword)
        {
            var fallback = ActionImportExportParsingHelper.ExtractStringValue(t.Configuration, "KeywordName") ?? t.Name;
            keywordDef = t.KeywordId.HasValue && keywordById.TryGetValue(t.KeywordId.Value, out var kw)
                ? ActionKeywordImportExportDto.FromKeyword(kw)
                : string.IsNullOrWhiteSpace(fallback) ? null : new ActionKeywordImportExportDto { CommandName = fallback };
        }
        else if (t.Type == TriggerTypes.Timer)
        {
            var fallback = ActionImportExportParsingHelper.ExtractStringValue(t.Configuration, "TimerGroupName");
            timerGroupDef = t.TimerGroupId.HasValue && timerGroupById.TryGetValue(t.TimerGroupId.Value, out var tg)
                ? TimerGroupImportExportDto.FromTimerGroup(tg)
                : string.IsNullOrWhiteSpace(fallback) ? null : new TimerGroupImportExportDto { Name = fallback };
        }
        else if (t.Type == TriggerTypes.DefaultCommand)
        {
            var config = ActionImportExportParsingHelper.GetDefaultCommandDefinition(new TriggerImportExportDto
            {
                Configuration = t.Configuration
            });
            if (config != null && !string.IsNullOrWhiteSpace(config.DefaultCommandName))
            {
                defaultCommandDef = new DefaultCommandTriggerImportExportDto
                {
                    DefaultCommandName = config.DefaultCommandName,
                    EventType = config.EventType
                };
            }
        }

        return new TriggerImportExportDto
        {
            Name = t.Name,
            Type = t.Type,
            Configuration = t.Configuration,
            Enabled = t.Enabled,
            CommandDefinition = commandDef,
            KeywordDefinition = keywordDef,
            TimerGroupDefinition = timerGroupDef,
            DefaultCommandDefinition = defaultCommandDef
        };
    }

    private sealed record ExistingResources(
        Dictionary<string, ActionCommand> Commands,
        Dictionary<string, ActionKeyword> Keywords,
        Dictionary<string, TimerGroup> TimerGroups,
        Dictionary<string, DefaultCommand> DefaultCommands);

    private async Task<ExistingResources> LoadExistingResourcesAsync()
    {
        var cmds = (await actionCommandService.GetAllAsync())
            .Where(c => !string.IsNullOrWhiteSpace(c.CommandName))
            .GroupBy(c => c.CommandName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var kws = (await keywordService.GetAllAsync())
            .Where(k => !string.IsNullOrWhiteSpace(k.CommandName))
            .GroupBy(k => k.CommandName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var tgs = (await autoTimers.GetTimerGroupsAsync())
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var dcs = (await commandHandler.GetDefaultCommandsFromDb())
            .Where(c => !string.IsNullOrWhiteSpace(c.CommandName))
            .GroupBy(c => c.CommandName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return new ExistingResources(cmds, kws, tgs, dcs);
    }

    private static List<ImportResourcePlanDto> BuildResourcePlans(ActionsImportExportPackage package, ExistingResources existing)
    {
        var map = new Dictionary<string, (string ResourceType, string SourceName, string Label, int Count, bool HasExisting, bool CanCreate, string Missing)>(StringComparer.OrdinalIgnoreCase);

        void Add(string type, string rawName, string label, bool hasExisting, bool canCreate, string missing)
        {
            var name = rawName.Trim();
            if (string.IsNullOrWhiteSpace(name)) return;
            var key = $"{type}:{name}";
            if (map.TryGetValue(key, out var cur))
            {
                map[key] = (cur.ResourceType, cur.SourceName, cur.Label, cur.Count + 1, cur.HasExisting || hasExisting, cur.CanCreate || canCreate, cur.Missing);
            }
            else
            {
                map[key] = (type, name, label, 1, hasExisting, canCreate, missing);
            }
        }

        foreach (var action in package.Actions)
        {
            foreach (var trigger in action.Triggers ?? [])
            {
                if (trigger.Type == TriggerTypes.Command)
                {
                    var cmdName = trigger.CommandDefinition?.CommandName
                        ?? ActionImportExportParsingHelper.ExtractStringValue(trigger.Configuration, "CommandName")
                        ?? trigger.Name?.TrimStart('!');
                    if (!string.IsNullOrWhiteSpace(cmdName))
                    {
                        Add("Command", cmdName, "Command", existing.Commands.ContainsKey(cmdName.Trim()), true,
                            $"Command '!{cmdName.Trim()}' cannot be created because the package did not include enough data.");
                    }
                }
                else if (trigger.Type == TriggerTypes.Keyword)
                {
                    var kwName = trigger.KeywordDefinition?.CommandName
                        ?? ActionImportExportParsingHelper.ExtractStringValue(trigger.Configuration, "KeywordName")
                        ?? trigger.Name;
                    if (!string.IsNullOrWhiteSpace(kwName))
                    {
                        Add("Keyword", kwName, "Keyword", existing.Keywords.ContainsKey(kwName.Trim()), trigger.KeywordDefinition != null,
                            $"Keyword '{kwName.Trim()}' does not exist and this package did not include its full definition.");
                    }
                }
                else if (trigger.Type == TriggerTypes.Timer)
                {
                    var tgName = trigger.TimerGroupDefinition?.Name
                        ?? ActionImportExportParsingHelper.ExtractStringValue(trigger.Configuration, "TimerGroupName")
                        ?? trigger.Name;
                    if (!string.IsNullOrWhiteSpace(tgName))
                    {
                        Add("TimerGroup", tgName, "Timer Group", existing.TimerGroups.ContainsKey(tgName.Trim()), trigger.TimerGroupDefinition != null,
                            $"Timer group '{tgName.Trim()}' does not exist and this package did not include its full settings.");
                    }
                }
                else if (trigger.Type == TriggerTypes.DefaultCommand)
                {
                    var def = ActionImportExportParsingHelper.GetDefaultCommandDefinition(trigger);
                    if (def != null && !string.IsNullOrWhiteSpace(def.DefaultCommandName))
                    {
                        Add("DefaultCommand", def.DefaultCommandName, "Default Command",
                            existing.DefaultCommands.ContainsKey(def.DefaultCommandName.Trim()), false,
                            $"Default command '{def.DefaultCommandName.Trim()}' is missing. Enable the owning feature or create it before importing.");
                    }
                    else
                    {
                        var fallbackLabel = string.IsNullOrWhiteSpace(trigger.Name) ? "(missing default command)" : trigger.Name.Trim();
                        Add("DefaultCommand", fallbackLabel, "Default Command", false, false,
                            $"Default command trigger '{fallbackLabel}' does not contain a usable default command definition.");
                    }
                }
            }
        }

        return map.Select(kvp =>
        {
            var v = kvp.Value;
            return new ImportResourcePlanDto(
                kvp.Key,
                v.ResourceType,
                v.SourceName,
                v.Label,
                v.Count,
                v.HasExisting,
                v.CanCreate,
                v.HasExisting ? "UseExisting" : "CreateNew",
                v.HasExisting ? $"{v.SourceName}_imported" : v.SourceName,
                v.Missing);
        })
        .OrderBy(p => p.DisplayTypeLabel, StringComparer.OrdinalIgnoreCase)
        .ThenBy(p => p.SourceName, StringComparer.OrdinalIgnoreCase)
        .ToList();
    }

    private sealed record TriggerDefinitionLookup(
        Dictionary<string, ActionCommandImportExportDto> Commands,
        Dictionary<string, ActionKeywordImportExportDto> Keywords,
        Dictionary<string, TimerGroupImportExportDto> TimerGroups);

    private static TriggerDefinitionLookup CollectTriggerDefinitions(ActionsImportExportPackage package)
    {
        var cmds = new Dictionary<string, ActionCommandImportExportDto>(StringComparer.OrdinalIgnoreCase);
        var kws = new Dictionary<string, ActionKeywordImportExportDto>(StringComparer.OrdinalIgnoreCase);
        var tgs = new Dictionary<string, TimerGroupImportExportDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var action in package.Actions)
        {
            foreach (var tr in action.Triggers ?? [])
            {
                if (tr.CommandDefinition != null && !string.IsNullOrWhiteSpace(tr.CommandDefinition.CommandName))
                    cmds.TryAdd(tr.CommandDefinition.CommandName.Trim(), tr.CommandDefinition);
                if (tr.KeywordDefinition != null && !string.IsNullOrWhiteSpace(tr.KeywordDefinition.CommandName))
                    kws.TryAdd(tr.KeywordDefinition.CommandName.Trim(), tr.KeywordDefinition);
                if (tr.TimerGroupDefinition != null && !string.IsNullOrWhiteSpace(tr.TimerGroupDefinition.Name))
                    tgs.TryAdd(tr.TimerGroupDefinition.Name.Trim(), tr.TimerGroupDefinition);
            }
        }

        return new TriggerDefinitionLookup(cmds, kws, tgs);
    }

    private static TriggerType? BuildImportedTrigger(
        TriggerImportExportDto tr,
        Dictionary<string, ActionCommand> resolvedCommands,
        Dictionary<string, ActionKeyword> resolvedKeywords,
        Dictionary<string, TimerGroup> resolvedTimerGroups,
        Dictionary<string, DefaultCommand> resolvedDefaultCommands)
    {
        var entity = new TriggerType
        {
            Id = Guid.Empty,
            Name = tr.Name ?? tr.Type.ToString(),
            Type = tr.Type,
            Configuration = tr.Configuration ?? string.Empty,
            Enabled = tr.Enabled
        };

        if (tr.Type == TriggerTypes.Command)
        {
            var name = (tr.CommandDefinition?.CommandName
                ?? ActionImportExportParsingHelper.ExtractStringValue(tr.Configuration ?? string.Empty, "CommandName")
                ?? tr.Name?.TrimStart('!') ?? string.Empty).Trim();
            if (!resolvedCommands.TryGetValue(name, out var cmd)) return null;
            entity.CommandId = cmd.Id;
            entity.Name = $"!{cmd.CommandName}";
        }
        else if (tr.Type == TriggerTypes.Keyword)
        {
            var name = (tr.KeywordDefinition?.CommandName
                ?? ActionImportExportParsingHelper.ExtractStringValue(tr.Configuration ?? string.Empty, "KeywordName")
                ?? tr.Name ?? string.Empty).Trim();
            if (!resolvedKeywords.TryGetValue(name, out var kw)) return null;
            entity.KeywordId = kw.Id;
            entity.Name = kw.CommandName;
        }
        else if (tr.Type == TriggerTypes.Timer)
        {
            var name = (tr.TimerGroupDefinition?.Name
                ?? ActionImportExportParsingHelper.ExtractStringValue(tr.Configuration ?? string.Empty, "TimerGroupName")
                ?? tr.Name ?? string.Empty).Trim();
            if (!resolvedTimerGroups.TryGetValue(name, out var tg)) return null;
            entity.TimerGroupId = tg.Id;
            entity.Name = tg.Name;
        }
        else if (tr.Type == TriggerTypes.DefaultCommand)
        {
            var def = ActionImportExportParsingHelper.GetDefaultCommandDefinition(tr);
            if (def == null || !resolvedDefaultCommands.TryGetValue(def.DefaultCommandName.Trim(), out var dc)) return null;
            entity.DefaultCommandId = dc.Id;
        }

        return entity;
    }

    private static List<SubActionType> NormalizeSubActions(
        List<SubActionType> items,
        Dictionary<string, ActionCommand> resolvedCommands)
    {
        for (var i = 0; i < items.Count; i++)
        {
            items[i].Id = Guid.Empty;
            items[i].Index = i;
            if (items[i] is ToggleCommandDisabledType toggle &&
                !string.IsNullOrWhiteSpace(toggle.CommandName) &&
                resolvedCommands.TryGetValue(toggle.CommandName.Trim().TrimStart('!'), out var mappedToggle))
            {
                toggle.CommandName = mappedToggle.CommandName;
            }
            else if (items[i] is ExecuteCommandType execCmd &&
                !string.IsNullOrWhiteSpace(execCmd.CommandName) &&
                resolvedCommands.TryGetValue(execCmd.CommandName.Trim().TrimStart('!'), out var mappedExec))
            {
                execCmd.CommandName = mappedExec.CommandName;
            }
            else if (items[i] is LogicIfElseType ifElse)
            {
                ifElse.TrueSubActions = NormalizeSubActions(ifElse.TrueSubActions ?? [], resolvedCommands);
                ifElse.FalseSubActions = NormalizeSubActions(ifElse.FalseSubActions ?? [], resolvedCommands);
            }
        }
        return items;
    }

    private static bool RelinkSubActions(
        List<SubActionType>? items,
        Dictionary<Guid, Guid> oldToNewIdMap,
        Dictionary<string, List<Guid>> actionsByName,
        string ownerActionName,
        List<string> errors,
        ref int relinkCount)
    {
        if (items == null) return false;
        var changed = false;
        foreach (var item in items)
        {
            if (item is ExecuteActionType exec)
            {
                if (exec.ActionId.HasValue && exec.ActionId.Value != Guid.Empty && oldToNewIdMap.TryGetValue(exec.ActionId.Value, out var remapped) && remapped != exec.ActionId.Value)
                {
                    exec.ActionId = remapped;
                    relinkCount++;
                    changed = true;
                }
                else if ((!exec.ActionId.HasValue || exec.ActionId.Value == Guid.Empty) && !string.IsNullOrWhiteSpace(exec.Text))
                {
                    var targetName = exec.Text.Trim();
                    if (actionsByName.TryGetValue(targetName, out var matches))
                    {
                        if (matches.Count == 1)
                        {
                            exec.ActionId = matches[0];
                            relinkCount++;
                            changed = true;
                        }
                        else if (matches.Count > 1)
                        {
                            errors.Add($"Skipped relinking ExecuteAction '{targetName}' in '{ownerActionName}': multiple actions share that name.");
                        }
                    }
                }
            }
            else if (item is LogicIfElseType ifElse)
            {
                changed |= RelinkSubActions(ifElse.TrueSubActions, oldToNewIdMap, actionsByName, ownerActionName, errors, ref relinkCount);
                changed |= RelinkSubActions(ifElse.FalseSubActions, oldToNewIdMap, actionsByName, ownerActionName, errors, ref relinkCount);
            }
        }
        return changed;
    }

    private static string SanitizeFileName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? "export"
            : string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));
}
