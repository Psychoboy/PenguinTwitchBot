using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Queues;

namespace PenguinTwitchBot.Bot.Actions.Recipes;

public enum StarterPackItemStatus
{
    Created,
    NeedsChanges,
    NotCreated,
    Failed
}

public sealed record StarterPackSelection(string ItemId, IReadOnlyDictionary<string, string> Values);

public sealed record StarterPackItemResult(string ItemId, StarterPackItemStatus Status, string Message, IReadOnlyList<string> Warnings);

public interface IStarterPackService
{
    Task<IReadOnlySet<string>> GetAddedItemIdsAsync(StarterPack pack);

    /// <summary>
    /// Checks every selected item before creating any. If one needs changes nothing is created; if one fails later,
    /// the others are kept.
    /// </summary>
    Task<IReadOnlyList<StarterPackItemResult>> CreateAsync(StarterPack pack, IReadOnlyList<StarterPackSelection> selections);
}

public sealed class StarterPackService(
    IActionRecipeRegistry registry,
    IActionRecipeCreationService creationService,
    IActionManagementService actionService,
    IActionCommandService commandService,
    IQueueManager queueManager,
    IPointsSystem pointsSystem,
    ILogger<StarterPackService> logger) : IStarterPackService
{
    private sealed record PreparedItem(StarterPackItem Item, IActionRecipe Recipe, RecipeCreationRequest Request, IReadOnlyList<string> Commands);

    public async Task<IReadOnlySet<string>> GetAddedItemIdsAsync(StarterPack pack)
    {
        var actionNames = (await actionService.GetActionSummariesAsync()).Select(action => action.Name).ToList();
        return pack.Items
            .Where(item => CreatedActionNames(item, item.ActionName).Any(name => actionNames.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .Select(item => item.Id)
            .ToHashSet();
    }

    public async Task<IReadOnlyList<StarterPackItemResult>> CreateAsync(StarterPack pack, IReadOnlyList<StarterPackSelection> selections)
    {
        var results = new List<StarterPackItemResult>();
        var prepared = new List<PreparedItem>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var selection in selections.DistinctBy(selection => selection.ItemId))
        {
            var item = pack.Items.First(item => item.Id == selection.ItemId);
            try
            {
                var candidate = await PrepareAsync(item, selection.Values);
                if (!usedNames.Add(candidate.Request.ActionName))
                    throw new RecipeCreationException($"Another item is already called '{candidate.Request.ActionName}'.");
                foreach (var command in candidate.Commands)
                {
                    if (!usedCommands.Add(command))
                        throw new RecipeCreationException($"!{command} is used twice. Choose a different command.");
                    if (await commandService.CommandExistsAsync(command))
                        throw new RecipeCreationException($"!{command} already exists. Choose a different command.");
                }
                await creationService.ValidateAsync(candidate.Recipe, candidate.Request);
                prepared.Add(candidate);
            }
            catch (RecipeCreationException ex)
            {
                results.Add(new StarterPackItemResult(item.Id, StarterPackItemStatus.NeedsChanges, ex.Message, []));
            }
        }

        if (results.Count > 0)
        {
            results.AddRange(prepared.Select(item => new StarterPackItemResult(
                item.Item.Id, StarterPackItemStatus.NotCreated, "Ready. Waiting for the other items to be fixed.", [])));
            return results;
        }

        foreach (var item in prepared)
        {
            try
            {
                var created = await creationService.CreateAsync(item.Recipe, item.Request);
                results.Add(new StarterPackItemResult(item.Item.Id, StarterPackItemStatus.Created, created.Message, created.Warnings));
            }
            catch (RecipeCreationException ex)
            {
                results.Add(new StarterPackItemResult(item.Item.Id, StarterPackItemStatus.Failed, ex.Message, []));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not create starter pack item {ItemId}", item.Item.Id);
                results.Add(new StarterPackItemResult(item.Item.Id, StarterPackItemStatus.Failed, "Something went wrong. The log has the details.", []));
            }
        }
        return results;
    }

    private async Task<PreparedItem> PrepareAsync(StarterPackItem item, IReadOnlyDictionary<string, string> submitted)
    {
        var recipe = registry.GetById(item.RecipeId);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var commands = new List<string>();

        foreach (var field in item.Fields.Prepend(new StarterPackField(StarterPacks.ActionNameKey, "Name", item.ActionName)))
        {
            var value = (submitted.GetValueOrDefault(field.Key) ?? field.Value).Trim();
            if (field.Type == StarterPackFieldType.Command)
            {
                value = ChatCommandRecipeBase.NormalizeCommandName(value);
                if (value.Any(char.IsWhiteSpace))
                    throw new RecipeCreationException($"{field.Label} can't contain spaces.");
                commands.Add(value);
            }
            else if (field.Type == StarterPackFieldType.PointType && value.Length == 0)
            {
                value = (await pointsSystem.GetPointTypes()).FirstOrDefault()?.Name ?? string.Empty;
            }
            else if (field.Type == StarterPackFieldType.Number && (!int.TryParse(value, out var number) || number < 1))
            {
                throw new RecipeCreationException($"{field.Label} must be a whole number above 0.");
            }
            if (value.Length == 0)
                throw new RecipeCreationException($"{field.Label} is required.");
            values[field.Key] = value;
        }

        var parameters = recipe.Parameters
            .Where(parameter => parameter.DefaultValue.Length > 0)
            .ToDictionary(parameter => parameter.Key, parameter => parameter.DefaultValue, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in item.Parameters.Concat(values))
        {
            if (recipe.Parameters.Any(parameter => parameter.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
                parameters[key] = FillTokens(value, values);
        }

        var queueName = recipe.RecommendedQueueName ?? ActionRecipeCreationService.DefaultQueueName;
        var needsQueue = !queueName.Equals(ActionRecipeCreationService.DefaultQueueName, StringComparison.OrdinalIgnoreCase) &&
                         !(await queueManager.GetAllQueuesAsync()).Any(queue => queue.Name.Equals(queueName, StringComparison.OrdinalIgnoreCase));

        return new PreparedItem(item, recipe, new RecipeCreationRequest(
            values[StarterPacks.ActionNameKey],
            recipe.SuggestedGroupName ?? string.Empty,
            queueName,
            recipe.RequiresCommand ? values.GetValueOrDefault(StarterPacks.CommandNameKey, string.Empty) : string.Empty,
            parameters,
            Rank.Viewer,
            0,
            item.CommandGlobalCooldown,
            item.BuildTriggers(),
            needsQueue ? new QueueConfiguration { Name = queueName, MaxConcurrentActions = 1 } : null), commands);
    }

    private static string FillTokens(string template, Dictionary<string, string> values) =>
        values.Aggregate(template, (text, pair) => text.Replace($"{{{pair.Key}}}", pair.Value, StringComparison.Ordinal));

    private IEnumerable<string> CreatedActionNames(StarterPackItem item, string actionName) => registry.GetById(item.RecipeId) switch
    {
        ITimerGroupActionRecipe => [$"{actionName} - 1"],
        IRaffleSetupActionRecipe => [$"Raffle: {actionName} Start"],
        _ => [actionName]
    };
}
