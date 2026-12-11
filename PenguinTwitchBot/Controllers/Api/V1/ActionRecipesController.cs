using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.Recipes;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using static PenguinTwitchBot.Controllers.Api.V1.ActionsAdminHelpers;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionRecipesController(
    IActionManagementService actionService,
    IActionCommandService actionCommandService,
    IAutoTimers autoTimers) : ControllerBase
{
    [HttpGet("recipes")]
    [ProducesResponseType(typeof(IReadOnlyList<ActionRecipeDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ActionRecipeDto>> GetRecipes()
    {
        var registry = HttpContext?.RequestServices.GetService<IActionRecipeRegistry>();
        if (registry == null) return Ok(Array.Empty<ActionRecipeDto>());

        var list = registry.GetAll().Select(r => new ActionRecipeDto(
            r.Id,
            r.Title,
            r.Category,
            r.Description,
            r.RequiresCommand,
            r.SupportsVariables,
            r.RecommendedQueueName,
            r.SuggestedGroupName,
            r.Parameters.Select(p => new ActionRecipeParameterDto(
                p.Key,
                p.Label,
                p.HelperText,
                p.Type.ToString(),
                p.DefaultValue,
                p.Required)).ToList())).ToList();

        return Ok(list);
    }

    [HttpPost("recipes/{recipeId}/create")]
    [ProducesResponseType(typeof(ActionDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ActionDetailDto>> CreateFromRecipe(string recipeId, [FromBody] CreateFromRecipeRequest request)
    {
        var registry = HttpContext?.RequestServices.GetService<IActionRecipeRegistry>();
        if (registry == null)
        {
            return Problem(title: "Recipes unavailable", detail: "Action recipe registry is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        IActionRecipe recipe;
        try
        {
            recipe = registry.GetById(recipeId);
        }
        catch (KeyNotFoundException)
        {
            return Problem(title: "Recipe not found", detail: $"Unknown recipe '{recipeId}'.", statusCode: StatusCodes.Status404NotFound);
        }

        var actionName = string.IsNullOrWhiteSpace(request.ActionName) ? recipe.Title : request.ActionName.Trim();
        var queueName = string.IsNullOrWhiteSpace(request.QueueName)
            ? (recipe.RecommendedQueueName ?? "default")
            : request.QueueName.Trim();
        var groupName = string.IsNullOrWhiteSpace(request.GroupName)
            ? (recipe.SuggestedGroupName ?? string.Empty)
            : request.GroupName.Trim();
        var parameters = request.Parameters ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (recipe is ITimerGroupActionRecipe timerRecipe)
        {
            var timerGroup = timerRecipe.BuildTimerGroup(parameters);
            await autoTimers.AddTimerGroup(timerGroup);
            var ctx = new ActionRecipeContext(actionName, queueName, string.Empty, Guid.Empty);
            var builtActions = timerRecipe.BuildTimerActions(ctx, timerGroup, parameters);
            ActionType? firstCreated = null;
            foreach (var act in builtActions)
            {
                if (!string.IsNullOrWhiteSpace(groupName)) act.Group = groupName;
                var created = await actionService.CreateActionAsync(act);
                firstCreated ??= created;
                await autoTimers.AddActionToTimerGroup(timerGroup.Id, created.Id);
            }
            if (firstCreated == null)
            {
                return Problem(title: "Recipe produced no actions", detail: "The timer recipe did not generate any actions.", statusCode: StatusCodes.Status400BadRequest);
            }
            return StatusCode(StatusCodes.Status201Created, MapAction(firstCreated));
        }

        if (recipe is IRaffleSetupActionRecipe raffleRecipe)
        {
            var raffleSetupService = HttpContext?.RequestServices.GetService<IRaffleSetupService>();
            if (raffleSetupService == null)
            {
                return Problem(title: "Raffle service unavailable", detail: "Raffle setup service is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            var raffleRequest = raffleRecipe.BuildRequest(groupName, queueName, parameters);
            var result = await raffleSetupService.CreateAsync(raffleRequest);
            if (!result.Success)
            {
                return Problem(
                    title: "Raffle setup failed",
                    detail: result.Errors.Count > 0 ? string.Join("; ", result.Errors) : "No raffle actions were created.",
                    statusCode: StatusCodes.Status400BadRequest);
            }
            var firstId = result.StartActionId ?? result.JoinActionId ?? result.EndActionId;
            var first = firstId.HasValue ? await actionService.GetActionByIdAsync(firstId.Value) : null;
            if (first == null)
            {
                return Problem(title: "Raffle setup failed", detail: "Created raffle action could not be loaded.", statusCode: StatusCodes.Status400BadRequest);
            }
            return StatusCode(StatusCodes.Status201Created, MapAction(first));
        }

        Guid commandId = Guid.Empty;
        var cleanCommandName = (request.CommandName ?? string.Empty).Trim().TrimStart('!');
        if (recipe.RequiresCommand)
        {
            if (string.IsNullOrWhiteSpace(cleanCommandName))
            {
                return Problem(title: "Command name required", detail: "This recipe requires a chat command trigger name.", statusCode: StatusCodes.Status400BadRequest);
            }
            var existingCmds = await actionCommandService.GetAllAsync();
            var match = existingCmds.FirstOrDefault(c => c.CommandName.Equals(cleanCommandName, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                commandId = match.Id;
            }
            else
            {
                var createdCmd = await actionCommandService.AddAsync(new PenguinTwitchBot.Database.Bot.Models.Commands.ActionCommand
                {
                    CommandName = cleanCommandName,
                    Category = groupName,
                    Description = recipe.Description
                });
                commandId = createdCmd.Id;
            }
        }

        var recipeCtx = new ActionRecipeContext(actionName, queueName, cleanCommandName, commandId);
        var built = recipe.Build(recipeCtx, parameters);
        if (!string.IsNullOrWhiteSpace(groupName))
        {
            built.Group = groupName;
        }
        var saved = await actionService.CreateActionAsync(built);
        if (recipe.RequiresCommand && commandId != Guid.Empty && (saved.Triggers == null || saved.Triggers.Count == 0))
        {
            await actionService.CreateTriggerAsync(new TriggerType
            {
                ActionId = saved.Id,
                Name = $"!{cleanCommandName}",
                Type = TriggerTypes.Command,
                CommandId = commandId,
                Enabled = true
            });
            saved = await actionService.GetActionByIdAsync(saved.Id) ?? saved;
        }
        return StatusCode(StatusCodes.Status201Created, MapAction(saved));
    }
}
