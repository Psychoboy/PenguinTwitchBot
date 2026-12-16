using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Queues;
using PenguinTwitchBot.Database.Repository;
using static PenguinTwitchBot.Controllers.Api.V1.ActionsAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionRecipesController(
    IActionRecipeRegistry registry,
    IActionRecipeCreationService creationService,
    IStarterPackService starterPacks,
    IActionManagementService actionService,
    IActionCommandService commandService,
    IQueueManager queueManager,
    ITwitchService twitchService,
    IWebSocketMessenger webSocketMessenger,
    IServiceScopeFactory scopeFactory,
    ILogger<ActionRecipesController> logger) : ControllerBase
{
    [HttpGet("recipes")]
    [ProducesResponseType(typeof(IReadOnlyList<ActionRecipeDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ActionRecipeDto>> GetRecipes() =>
        Ok(registry.GetAll().Select(ToDto).ToList());

    [HttpGet("recipes/context")]
    [ProducesResponseType(typeof(RecipeWizardContextDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RecipeWizardContextDto>> GetWizardContext()
    {
        var queues = (await queueManager.GetAllQueuesAsync())
            .Where(queue => !queue.Name.Equals(ActionRecipeCreationService.DefaultQueueName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(queue => queue.Name, StringComparer.OrdinalIgnoreCase)
            .Select(queue => new RecipeQueueOptionDto(queue.Name, queue.Enabled))
            .ToList();
        var groups = (await actionService.GetActionSummariesAsync())
            .Select(action => action.Group?.Trim())
            .Where(group => !string.IsNullOrWhiteSpace(group))
            .Select(group => group!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var commands = (await commandService.GetAllAsync())
            .Where(command => !string.IsNullOrWhiteSpace(command.CommandName))
            .GroupBy(command => command.CommandName, StringComparer.OrdinalIgnoreCase)
            .Select(group => new RecipeCommandOptionDto(group.First().CommandName, group.Any(command => !command.Disabled)))
            .OrderBy(command => command.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var counterNames = (await services.GetRequiredService<ICounterService>().GetAllCountersAsync())
            .Select(counter => counter.CounterName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var pointTypes = (await services.GetRequiredService<IPointsSystem>().GetPointTypes())
            .OrderBy(pointType => pointType.Name, StringComparer.OrdinalIgnoreCase)
            .Select(pointType => new ActionRefOptionDto(pointType.Id, pointType.Name))
            .ToList();

        return Ok(new RecipeWizardContextDto(
            queues,
            groups,
            commands,
            counterNames,
            pointTypes,
            await GetFishingCategoriesAsync(services),
            await IsFireworksWidgetPresentAsync(services)));
    }

    [HttpGet("recipes/channel-point-rewards")]
    [ProducesResponseType(typeof(IReadOnlyList<RecipeChannelPointRewardDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<IReadOnlyList<RecipeChannelPointRewardDto>>> GetChannelPointRewards()
    {
        try
        {
            var rewards = (await twitchService.GetChannelPointRewards(true))
                .Where(reward => !string.IsNullOrWhiteSpace(reward.Title))
                .GroupBy(reward => reward.Title, StringComparer.OrdinalIgnoreCase)
                .Select(group => new RecipeChannelPointRewardDto(group.First().Title, group.First().Cost))
                .OrderBy(reward => reward.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return Ok(rewards);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load channel point rewards for the recipe wizard");
            return Problem(title: "Channel point rewards unavailable", detail: "Could not load channel point rewards from Twitch.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("recipes/fireworks-test")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TestFireworks([FromBody] RecipeFireworksTestRequest request)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        if (!await IsFireworksWidgetPresentAsync(scope.ServiceProvider))
            return Problem(title: "No Fireworks widget", detail: "No enabled Fireworks widget is configured in an overlay layout.", statusCode: StatusCodes.Status409Conflict);

        await webSocketMessenger.AddToQueue(new WsEvent
        {
            Event = new WsEventType { Source = "SubAction", Type = "Fireworks" },
            Data = new Dictionary<string, object>
            {
                ["jobId"] = Guid.NewGuid().ToString("N"),
                ["count"] = Math.Clamp(request.BurstCount, 1, 100),
                ["delayMs"] = Math.Clamp(request.DelayMilliseconds, 0, 60000),
                ["shell"] = request.Shell?.Trim() ?? string.Empty,
                ["size"] = request.Size?.Trim() ?? string.Empty
            }
        });
        return NoContent();
    }

    [HttpPost("recipes/{recipeId}/create")]
    [ProducesResponseType(typeof(CreateFromRecipeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateFromRecipeResponse>> CreateFromRecipe(string recipeId, [FromBody] CreateFromRecipeRequest request)
    {
        IActionRecipe recipe;
        try
        {
            recipe = registry.GetById(recipeId);
        }
        catch (KeyNotFoundException)
        {
            return Problem(title: "Recipe not found", detail: $"Unknown recipe '{recipeId}'.", statusCode: StatusCodes.Status404NotFound);
        }

        var rank = Rank.Viewer;
        if (!string.IsNullOrWhiteSpace(request.CommandMinimumRank) && !Enum.TryParse(request.CommandMinimumRank, true, out rank))
            return Problem(title: "Invalid rank", detail: $"Unknown rank '{request.CommandMinimumRank}'.", statusCode: StatusCodes.Status400BadRequest);

        var triggers = new List<TriggerType>();
        foreach (var trigger in request.Triggers ?? [])
        {
            if (!Enum.TryParse<TriggerTypes>(trigger.Type, true, out var triggerType))
                return Problem(title: "Invalid trigger type", detail: $"Unknown trigger type '{trigger.Type}'.", statusCode: StatusCodes.Status400BadRequest);
            triggers.Add(new TriggerType
            {
                Name = string.IsNullOrWhiteSpace(trigger.Name) ? triggerType.ToString() : trigger.Name.Trim(),
                Type = triggerType,
                Configuration = trigger.Configuration ?? string.Empty,
                Enabled = true,
                TimerGroupId = trigger.TimerGroupId,
                CommandId = trigger.CommandId,
                DefaultCommandId = trigger.DefaultCommandId,
                KeywordId = trigger.KeywordId
            });
        }

        QueueConfiguration? newQueue = null;
        if (request.NewQueue is { } queueRequest)
        {
            if (string.IsNullOrWhiteSpace(queueRequest.Name))
                return Problem(title: "Queue name required", detail: "Enter a name for the new queue.", statusCode: StatusCodes.Status400BadRequest);
            newQueue = new QueueConfiguration
            {
                Name = queueRequest.Name.Trim(),
                IsBlocking = queueRequest.IsBlocking,
                Enabled = queueRequest.Enabled,
                MaxConcurrentActions = Math.Max(1, queueRequest.MaxConcurrentActions)
            };
        }

        try
        {
            var result = await creationService.CreateAsync(recipe, new RecipeCreationRequest(
                request.ActionName ?? string.Empty,
                request.GroupName?.Trim() ?? string.Empty,
                request.QueueName ?? string.Empty,
                request.CommandName ?? string.Empty,
                request.Parameters ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                rank,
                request.CommandUserCooldown,
                request.CommandGlobalCooldown,
                triggers,
                newQueue));
            return StatusCode(StatusCodes.Status201Created, new CreateFromRecipeResponse(MapAction(result.Action), result.Message, result.Warnings));
        }
        catch (RecipeCreationException ex)
        {
            return Problem(
                title: ex.IsConflict ? "Conflict" : "Invalid recipe configuration",
                detail: ex.Message,
                statusCode: ex.IsConflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest);
        }
    }

    [HttpGet("starter-packs")]
    [ProducesResponseType(typeof(IReadOnlyList<StarterPackDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StarterPackDto>>> GetStarterPacks()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var pointTypes = (await scope.ServiceProvider.GetRequiredService<IPointsSystem>().GetPointTypes())
            .Select(pointType => pointType.Name)
            .ToList();
        var packs = new List<StarterPackDto>();
        foreach (var pack in StarterPacks.All)
        {
            var added = await starterPacks.GetAddedItemIdsAsync(pack);
            packs.Add(new StarterPackDto(pack.Id, pack.Title, pack.Description, pack.Items.Select(item => new StarterPackItemDto(
                item.Id,
                item.Title,
                item.Description,
                item.ActionName,
                added.Contains(item.Id),
                item.Fields.Select(field => field.Type == StarterPackFieldType.PointType
                    ? new StarterPackFieldDto(field.Key, field.Label, field.Type.ToString(), pointTypes.FirstOrDefault() ?? string.Empty, field.Placeholder, field.HelperText, pointTypes)
                    : new StarterPackFieldDto(field.Key, field.Label, field.Type.ToString(), field.Value, field.Placeholder, field.HelperText, [])).ToList())).ToList()));
        }
        return Ok(packs);
    }

    [HttpPost("starter-packs/{packId}/create")]
    [ProducesResponseType(typeof(CreateStarterPackResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CreateStarterPackResponse>> CreateStarterPack(string packId, [FromBody] CreateStarterPackRequest request)
    {
        var pack = StarterPacks.All.FirstOrDefault(pack => pack.Id.Equals(packId, StringComparison.OrdinalIgnoreCase));
        if (pack == null)
            return Problem(title: "Starter pack not found", detail: $"Unknown starter pack '{packId}'.", statusCode: StatusCodes.Status404NotFound);
        if (request.Items is not { Count: > 0 } items)
            return Problem(title: "Nothing selected", detail: "Choose at least one item.", statusCode: StatusCodes.Status400BadRequest);
        if (items.Any(item => item is null || pack.Items.All(known => known.Id != item.ItemId)))
            return Problem(title: "Unknown item", detail: $"'{pack.Title}' doesn't have one of those items.", statusCode: StatusCodes.Status400BadRequest);

        var results = await starterPacks.CreateAsync(pack, items
            .Select(item => new StarterPackSelection(item.ItemId!, new Dictionary<string, string>(item.Values ?? [], StringComparer.OrdinalIgnoreCase)))
            .ToList());
        return Ok(new CreateStarterPackResponse(results
            .Select(result => new StarterPackItemResultDto(result.ItemId, result.Status.ToString(), result.Message, result.Warnings))
            .ToList()));
    }

    private static ActionRecipeDto ToDto(IActionRecipe recipe) => new(
        recipe.Id,
        recipe.Title,
        recipe.Category,
        recipe.Description,
        recipe.RequiresCommand,
        recipe.SupportsVariables,
        recipe.RecommendedQueueName,
        recipe.SuggestedGroupName,
        recipe.Parameters.Select(p => new ActionRecipeParameterDto(p.Key, p.Label, p.HelperText, p.Type.ToString(), p.DefaultValue, p.Required, p.ReplaceDefaultWhenInsertingVariable)).ToList(),
        recipe switch
        {
            ITimerGroupActionRecipe => "Timer",
            IRaffleSetupActionRecipe => "Raffle",
            ChannelPointActionRecipe => "ChannelPoint",
            TwitchResponseRecipeBase => "TwitchResponse",
            _ => "Standard"
        },
        recipe.SupportsCommandSettings,
        recipe.AllowsAdditionalTriggers,
        recipe.RequiresTrigger,
        recipe.TriggerRequirementDescription,
        recipe.TriggerButtonLabel,
        recipe.AllowedTriggerTypes?.Select(type => type.ToString()).ToList(),
        recipe.AllowedTwitchEventNames?.ToList(),
        recipe.VariableParameterKeys.ToList());

    private async Task<List<string>> GetFishingCategoriesAsync(IServiceProvider services)
    {
        try
        {
            var fishingService = services.GetService<IFishingService>();
            if (fishingService == null) return [];
            return (await fishingService.GetAllFishTypes())
                .Where(fish => fish.Enabled)
                .SelectMany(fish => fish.Categories)
                .Select(category => category.Category?.Trim())
                .Where(category => !string.IsNullOrWhiteSpace(category))
                .Select(category => category!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(category => category, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load fishing categories for the recipe wizard");
            return [];
        }
    }

    private async Task<bool> IsFireworksWidgetPresentAsync(IServiceProvider services)
    {
        try
        {
            var layouts = await services.GetRequiredService<IUnitOfWork>().OverlayLayouts.GetAllWithWidgetsAsync();
            return layouts.SelectMany(layout => layout.Widgets).Any(widget =>
                widget.IsEnabled && widget.WidgetType.Equals("fireworks", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not check for a Fireworks overlay widget");
            return false;
        }
    }
}
