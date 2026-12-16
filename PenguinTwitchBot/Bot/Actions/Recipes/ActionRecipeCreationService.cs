using PenguinTwitchBot.Helpers;
using System.Globalization;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Queues;
using PenguinTwitchBot.Database.Bot.Models.Timers;

namespace PenguinTwitchBot.Bot.Actions.Recipes;

public sealed class RecipeCreationException(string message, bool isConflict = false) : Exception(message)
{
    public bool IsConflict { get; } = isConflict;
}

public sealed record RecipeCreationRequest(
    string ActionName,
    string GroupName,
    string QueueName,
    string CommandName,
    IReadOnlyDictionary<string, string> Parameters,
    Rank CommandMinimumRank,
    int CommandUserCooldown,
    int CommandGlobalCooldown,
    IReadOnlyList<TriggerType> Triggers,
    QueueConfiguration? NewQueue);

public sealed record RecipeCreationResult(ActionType Action, string Message, IReadOnlyList<string> Warnings);

public interface IActionRecipeCreationService
{
    /// <summary>Runs the checks CreateAsync makes, name conflicts included, without creating anything.</summary>
    Task ValidateAsync(IActionRecipe recipe, RecipeCreationRequest request);

    Task<RecipeCreationResult> CreateAsync(IActionRecipe recipe, RecipeCreationRequest request);
}

public sealed class ActionRecipeCreationService(
    IActionManagementService actionService,
    IActionCommandService commandService,
    IQueueManager queueManager,
    IAutoTimers autoTimers,
    IRaffleSetupService raffleSetupService,
    IActionRecipeTagStore tagStore,
    ITwitchService twitchService,
    IServiceScopeFactory scopeFactory,
    ILogger<ActionRecipeCreationService> logger) : IActionRecipeCreationService
{
    public const string DefaultQueueName = "Default";
    private const int MaxCommandCooldownSeconds = 86400;
    private static readonly SemaphoreSlim CreateLock = new(1, 1);

    private sealed record PreparedRecipe(string ActionName, string QueueName, string CommandName, Dictionary<string, string> Parameters);

    public async Task ValidateAsync(IActionRecipe recipe, RecipeCreationRequest request)
    {
        try
        {
            var prepared = await PrepareAsync(recipe, request);
            switch (recipe)
            {
                case ITimerGroupActionRecipe timerRecipe:
                    await PrepareTimerGroupAsync(timerRecipe, prepared.ActionName, prepared.QueueName, prepared.Parameters);
                    break;
                case IRaffleSetupActionRecipe raffleRecipe:
                    raffleRecipe.BuildRequest(request.GroupName, prepared.QueueName, prepared.Parameters);
                    break;
                default:
                    await EnsureActionNamesAvailableAsync([prepared.ActionName]);
                    await FindReusableCommandAsync(prepared.CommandName);
                    break;
            }
        }
        catch (ArgumentException ex)
        {
            throw new RecipeCreationException(ex.Message);
        }
    }

    public async Task<RecipeCreationResult> CreateAsync(IActionRecipe recipe, RecipeCreationRequest request)
    {
        await CreateLock.WaitAsync();
        try
        {
            var (actionName, queueName, commandName, parameters) = await PrepareAsync(recipe, request);

            return recipe switch
            {
                ITimerGroupActionRecipe timerRecipe => await CreateTimerGroupAsync(timerRecipe, request, actionName, queueName, parameters),
                IRaffleSetupActionRecipe raffleRecipe => await CreateRaffleAsync(raffleRecipe, request, queueName, parameters),
                _ => await CreateStandardAsync(recipe, request, actionName, queueName, commandName, parameters)
            };
        }
        catch (ArgumentException ex)
        {
            throw new RecipeCreationException(ex.Message);
        }
        finally
        {
            CreateLock.Release();
        }
    }

    private async Task<PreparedRecipe> PrepareAsync(IActionRecipe recipe, RecipeCreationRequest request)
    {
        var parameters = new Dictionary<string, string>(request.Parameters, StringComparer.OrdinalIgnoreCase);
        var actionName = request.ActionName.Trim();
        var queueName = string.IsNullOrWhiteSpace(request.QueueName) ? DefaultQueueName : request.QueueName.Trim();
        var commandName = recipe.RequiresCommand
            ? ChatCommandRecipeBase.NormalizeCommandName(request.CommandName)
            : ChatCommandRecipeBase.NormalizeCommandName(parameters.GetValueOrDefault("CommandName"));

        if (string.IsNullOrWhiteSpace(actionName))
            throw new RecipeCreationException("Action name is required.");

        await ValidateQueueAsync(queueName, request.NewQueue);
        ValidateCommandAndTriggers(recipe, commandName, request.Triggers);
        await ValidateParametersAsync(recipe, parameters, commandName);
        return new PreparedRecipe(actionName, queueName, commandName, parameters);
    }

    private async Task<ActionCommand?> FindReusableCommandAsync(string commandName)
    {
        if (string.IsNullOrWhiteSpace(commandName)) return null;
        var command = await commandService.GetByCommandNameAsync(commandName);
        if (command == null && await commandService.CommandExistsAsync(commandName))
            throw new RecipeCreationException($"The command !{commandName} is already used by another command type.", isConflict: true);
        return command;
    }

    private async Task ValidateQueueAsync(string queueName, QueueConfiguration? newQueue)
    {
        var queues = await queueManager.GetAllQueuesAsync();
        if (newQueue != null)
        {
            if (!newQueue.Name.Equals(queueName, StringComparison.OrdinalIgnoreCase))
                throw new RecipeCreationException("The new queue must be the selected queue.");
            if (queueName.Equals(DefaultQueueName, StringComparison.OrdinalIgnoreCase))
                throw new RecipeCreationException("Default is reserved. Choose another queue name.");
            if (queues.Any(queue => queue.Name.Equals(queueName, StringComparison.OrdinalIgnoreCase)))
                throw new RecipeCreationException("A queue with that name already exists. Select it instead.", isConflict: true);
            if (!newQueue.Enabled)
                throw new RecipeCreationException("The new queue is disabled. Select another queue or create a new enabled queue.");
            return;
        }

        if (queueName.Equals(DefaultQueueName, StringComparison.OrdinalIgnoreCase))
            return;

        var existing = queues.FirstOrDefault(queue => queue.Name.Equals(queueName, StringComparison.OrdinalIgnoreCase))
            ?? throw new RecipeCreationException($"Queue '{queueName}' does not exist. Select an existing queue or create a new one.");
        if (!existing.Enabled)
            throw new RecipeCreationException("The selected queue is disabled. Choose an enabled queue or enable it in Actions > Queues.");
    }

    private static void ValidateCommandAndTriggers(IActionRecipe recipe, string commandName, IReadOnlyList<TriggerType> triggers)
    {
        if (recipe.RequiresCommand && string.IsNullOrWhiteSpace(commandName))
            throw new RecipeCreationException("Enter a single command name without spaces.");
        if (commandName.Any(char.IsWhiteSpace))
            throw new RecipeCreationException(recipe.RequiresCommand
                ? "Enter a single command name without spaces."
                : "Enter a single command name without spaces, or leave it blank.");

        if (triggers.Count > 0 && !recipe.AllowsAdditionalTriggers)
            throw new RecipeCreationException($"{recipe.Title} does not accept additional triggers.");
        foreach (var trigger in triggers)
        {
            if (recipe.AllowedTriggerTypes is { } allowedTypes && !allowedTypes.Contains(trigger.Type))
                throw new RecipeCreationException($"{trigger.Type} triggers are not supported by {recipe.Title}.");
            if (trigger.Type == TriggerTypes.TwitchEvent && recipe.AllowedTwitchEventNames is { } allowedEvents &&
                !allowedEvents.Contains(TwitchEventTriggerConfig.FromJson(trigger.Configuration).EventName, StringComparer.OrdinalIgnoreCase))
                throw new RecipeCreationException($"That Twitch event is not supported by {recipe.Title}.");
        }
        if (recipe.RequiresTrigger && !triggers.Any(recipe.IsRequiredTrigger))
            throw new RecipeCreationException($"Add a {recipe.TriggerRequirementDescription} for {recipe.Title}.");
    }

    private async Task ValidateParametersAsync(IActionRecipe recipe, Dictionary<string, string> parameters, string commandName)
    {
        string Get(string key) => parameters.GetValueOrDefault(key, string.Empty);
        bool IntInRange(string key, int min, int max) =>
            int.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max;
        bool AlertValid(string textKey, string durationKey, string volumeKey) =>
            !string.IsNullOrWhiteSpace(Get(textKey)) &&
            IntInRange(durationKey, 1, 60) &&
            float.TryParse(Get(volumeKey), NumberStyles.Float, CultureInfo.InvariantCulture, out var volume) && volume is >= 0 and <= 1;

        switch (recipe)
        {
            case AlertRecipe when !AlertValid("AlertText", "Duration", "Volume"):
                throw new RecipeCreationException("Enter alert text, a duration from 1 to 60 seconds, and a volume from 0 to 100%.");
            case TwitchResponseRecipeBase when !IntInRange("FireworksCount", 0, 100):
                throw new RecipeCreationException("Fireworks bursts must be between 0 and 100.");
            case TwitchResponseRecipeBase when bool.TryParse(Get("AlertEnabled"), out var alertEnabled) && alertEnabled &&
                                               !AlertValid("AlertText", "AlertDuration", "AlertVolume"):
                throw new RecipeCreationException("Enter alert text, a valid alert duration and volume, and fireworks bursts from 0 to 100.");
            case PointsRewardRecipe:
                await ValidatePointsRewardAsync(Get);
                break;
            case ChannelPointActionRecipe channelPointRecipe:
                await ValidateChannelPointRewardAsync(channelPointRecipe, parameters);
                break;
            case CommandAliasRecipe:
                await ValidateCommandAliasAsync(Get("TargetCommand"), commandName);
                break;
            case CommandGroupToggleRecipe:
                await ValidateCommandToggleAsync(CommandGroupToggleRecipe.ParseCommandNames(Get("CommandNamesJson")), Get("Operation"));
                break;
            case CounterCommandRecipe:
                await ValidateCounterAsync(Get("CounterName"), IntInRange("Step", 1, int.MaxValue));
                break;
            case TimedAnnouncementRecipe when string.IsNullOrWhiteSpace(Get("TimerName")) ||
                                              !IntInRange("IntervalSeconds", 30, 86400) ||
                                              !IntInRange("MinimumMessages", 0, 10000) ||
                                              !Enumerable.Range(1, 5).Any(index => !string.IsNullOrWhiteSpace(Get($"Message{index}"))):
                throw new RecipeCreationException("Enter a unique timer name, interval from 30 to 86400 seconds, a valid chat activity threshold, and at least one message.");
            case ObsSourceVisibilityRecipe when !Guid.TryParse(Get("OBSConnectionId"), out var connectionId) || connectionId == Guid.Empty ||
                                                string.IsNullOrWhiteSpace(Get("SceneName")) ||
                                                string.IsNullOrWhiteSpace(Get("SourceName")) ||
                                                !IntInRange("DurationSeconds", 1, 3600):
                throw new RecipeCreationException("Choose an OBS connection, scene, source, and a visibility duration from 1 to 3600 seconds.");
        }

        var missing = recipe.Parameters.FirstOrDefault(parameter => parameter.Required && string.IsNullOrWhiteSpace(Get(parameter.Key)));
        if (missing != null)
            throw new RecipeCreationException($"{missing.Label} is required.");
    }

    private async Task ValidatePointsRewardAsync(Func<string, string> get)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var pointsSystem = scope.ServiceProvider.GetRequiredService<IPointsSystem>();
        var pointTypes = await pointsSystem.GetPointTypes();
        var operation = get("Operation");
        if (!pointTypes.Any(pointType => pointType.Name.Equals(get("PointTypeName"), StringComparison.OrdinalIgnoreCase)) ||
            !Enum.TryParse<ManagePointsOperation>(operation, true, out var parsed) ||
            string.IsNullOrWhiteSpace(get("Amount")) ||
            (parsed != ManagePointsOperation.AddActive && string.IsNullOrWhiteSpace(get("TargetUser"))))
            throw new RecipeCreationException("Choose an existing point type, a valid operation, and its required amount and target user.");
    }

    private async Task ValidateChannelPointRewardAsync(ChannelPointActionRecipe recipe, Dictionary<string, string> parameters)
    {
        var titles = await GetManageableRewardTitlesAsync();
        if (IsCreatingReward(parameters))
        {
            var rewardRequest = recipe.BuildRewardRequest(parameters);
            if (titles.Contains(rewardRequest.Title, StringComparer.OrdinalIgnoreCase))
                throw new RecipeCreationException("A reward with that title already exists. Select it from the existing reward list instead.", isConflict: true);
        }
        else if (!titles.Contains(parameters.GetValueOrDefault("RewardTitle", string.Empty), StringComparer.OrdinalIgnoreCase))
        {
            throw new RecipeCreationException("Choose an existing reward or switch to Create new reward.");
        }
    }

    private async Task ValidateCommandAliasAsync(string targetCommand, string aliasCommandName)
    {
        var target = ChatCommandRecipeBase.NormalizeCommandName(targetCommand);
        var enabled = (await commandService.GetAllAsync()).Where(command => !command.Disabled);
        if (!enabled.Any(command => ChatCommandRecipeBase.NormalizeCommandName(command.CommandName).Equals(target, StringComparison.OrdinalIgnoreCase)))
            throw new RecipeCreationException("Choose an existing enabled command to alias.");
        if (target.Equals(aliasCommandName, StringComparison.OrdinalIgnoreCase))
            throw new RecipeCreationException("Choose an enabled target command that differs from the alias command.");
    }

    private async Task ValidateCommandToggleAsync(List<string> selected, string operation)
    {
        var names = (await commandService.GetAllAsync()).Select(command => command.CommandName).ToList();
        if (selected.Count == 0 ||
            selected.Any(name => !names.Contains(name, StringComparer.OrdinalIgnoreCase)) ||
            !(operation.Equals("Enable", StringComparison.OrdinalIgnoreCase) || operation.Equals("Disable", StringComparison.OrdinalIgnoreCase)))
            throw new RecipeCreationException("Choose at least one existing command and select Enable or Disable.");
    }

    private async Task ValidateCounterAsync(string counterName, bool stepValid)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var counters = await scope.ServiceProvider.GetRequiredService<ICounterService>().GetAllCountersAsync();
        if (!stepValid || !counters.Any(counter => counter.CounterName.Equals(counterName, StringComparison.OrdinalIgnoreCase)))
            throw new RecipeCreationException("Choose an existing counter and enter a positive increment amount.");
    }

    private async Task<List<string>> GetManageableRewardTitlesAsync()
    {
        try
        {
            return (await twitchService.GetChannelPointRewards(true))
                .Select(reward => reward.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .ToList();
        }
        catch (Exception ex)
        {
            throw new RecipeCreationException($"Could not load channel point rewards: {ex.Message}");
        }
    }

    private static bool IsCreatingReward(IReadOnlyDictionary<string, string> parameters) =>
        parameters.GetValueOrDefault("RewardMode", string.Empty).Equals("CreateNew", StringComparison.OrdinalIgnoreCase);

    private async Task EnsureActionNamesAvailableAsync(IEnumerable<string> names)
    {
        var existing = (await actionService.GetActionSummariesAsync()).Select(action => action.Name).ToList();
        var duplicate = names.FirstOrDefault(name => existing.Contains(name, StringComparer.OrdinalIgnoreCase));
        if (duplicate != null)
            throw new RecipeCreationException($"An action named '{duplicate}' already exists.", isConflict: true);
    }

    private async Task<bool> CreateQueueIfRequestedAsync(QueueConfiguration? newQueue)
    {
        if (newQueue == null) return false;
        await queueManager.CreateQueueAsync(newQueue);
        return true;
    }

    private async Task TagAsync(IEnumerable<Guid> actionIds, string recipeId, IReadOnlyDictionary<string, string> parameters, List<string> warnings)
    {
        foreach (var actionId in actionIds)
        {
            try
            {
                await tagStore.TagAsync(actionId, recipeId, parameters);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not save recipe tag for action {ActionId}", actionId);
                warnings.Add($"An action was created, but its recipe tag could not be saved: {ex.Message}");
            }
        }
    }

    private async Task RollBackAsync(string description, Func<Task> rollback, List<string> warnings)
    {
        try
        {
            await rollback();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Recipe rollback failed: {Description}", LogSanitizer.Clean(description));
            warnings.Add($"{description} could not be removed: {ex.Message}");
        }
    }

    private async Task<RecipeCreationResult> CreateStandardAsync(
        IActionRecipe recipe,
        RecipeCreationRequest request,
        string actionName,
        string queueName,
        string commandName,
        Dictionary<string, string> parameters)
    {
        await EnsureActionNamesAvailableAsync([actionName]);

        var command = await FindReusableCommandAsync(commandName);
        var warnings = new List<string>();
        var createdQueue = false;
        ActionCommand? createdCommand = null;
        string? createdRewardId = null;
        try
        {
            createdQueue = await CreateQueueIfRequestedAsync(request.NewQueue);
            if (command == null && !string.IsNullOrWhiteSpace(commandName))
            {
                createdCommand = await commandService.AddAsync(BuildRecipeCommand(recipe, request, commandName));
                command = createdCommand;
            }
            if (recipe is ChannelPointActionRecipe channelPointRecipe && IsCreatingReward(parameters))
                createdRewardId = await CreateChannelPointRewardAsync(channelPointRecipe, parameters);

            var action = recipe.Build(
                new ActionRecipeContext(actionName, queueName, command?.CommandName ?? string.Empty, command?.Id ?? Guid.Empty),
                parameters);
            action.Group = request.GroupName;
            action.Triggers ??= [];
            action.Triggers.AddRange(request.Triggers.Select(CloneTrigger));
            var created = await actionService.CreateActionAsync(action);
            createdRewardId = null;
            createdCommand = null;
            createdQueue = false;

            await TagAsync([created.Id], recipe.Id, parameters, warnings);
            var saved = await actionService.GetActionByIdAsync(created.Id) ?? created;
            return new RecipeCreationResult(saved, $"Created action '{saved.Name}' from {recipe.Title}.", warnings);
        }
        catch when (createdRewardId != null || createdCommand != null || createdQueue)
        {
            if (createdRewardId != null)
                await RollBackAsync("The new Twitch reward", () => twitchService.DeleteChannelPointReward(createdRewardId), warnings);
            if (createdCommand != null)
                await RollBackAsync($"Command !{createdCommand.CommandName}", () => commandService.DeleteAsync(createdCommand.Id), warnings);
            if (createdQueue)
                await RollBackAsync($"Queue '{queueName}'", () => queueManager.DeleteQueueAsync(queueName), warnings);
            foreach (var warning in warnings)
                logger.LogWarning("Recipe creation cleanup: {Warning}", LogSanitizer.Clean(warning));
            throw;
        }
    }

    private async Task<string> CreateChannelPointRewardAsync(ChannelPointActionRecipe recipe, Dictionary<string, string> parameters)
    {
        var rewardRequest = recipe.BuildRewardRequest(parameters);
        await twitchService.CreateChannelPointReward(rewardRequest);
        parameters["RewardTitle"] = rewardRequest.Title;
        var createdReward = (await twitchService.GetChannelPointRewards(true))
            .FirstOrDefault(reward => reward.Title.Equals(rewardRequest.Title, StringComparison.OrdinalIgnoreCase));
        if (createdReward is null || string.IsNullOrWhiteSpace(createdReward.Id))
            throw new RecipeCreationException("Twitch created the reward, but the new reward ID could not be loaded.");
        return createdReward.Id;
    }

    private static ActionCommand BuildRecipeCommand(IActionRecipe recipe, RecipeCreationRequest request, string commandName) => new()
    {
        CommandName = commandName,
        Category = $"Recipes / {recipe.Category}",
        Description = $"Created by recipe: {recipe.Id}",
        Disabled = false,
        MinimumRank = recipe.SupportsCommandSettings ? request.CommandMinimumRank : Rank.Viewer,
        UserCooldown = recipe.SupportsCommandSettings ? Math.Clamp(request.CommandUserCooldown, 0, MaxCommandCooldownSeconds) : 0,
        GlobalCooldown = recipe.SupportsCommandSettings ? Math.Clamp(request.CommandGlobalCooldown, 0, MaxCommandCooldownSeconds) : 0,
        SourceOnly = true
    };

    private async Task<(TimerGroup TimerGroup, IReadOnlyList<ActionType> Actions)> PrepareTimerGroupAsync(
        ITimerGroupActionRecipe recipe,
        string actionName,
        string queueName,
        Dictionary<string, string> parameters)
    {
        var timerGroup = recipe.BuildTimerGroup(parameters);
        if ((await autoTimers.GetTimerGroupsAsync()).Any(group => group.Name.Equals(timerGroup.Name, StringComparison.OrdinalIgnoreCase)))
            throw new RecipeCreationException($"A timer group named '{timerGroup.Name}' already exists.", isConflict: true);

        var actions = recipe.BuildTimerActions(new ActionRecipeContext(actionName, queueName, string.Empty, Guid.Empty), timerGroup, parameters);
        if (actions.Count == 0)
            throw new RecipeCreationException("The timer recipe did not generate any actions.");
        await EnsureActionNamesAvailableAsync(actions.Select(action => action.Name));
        return (timerGroup, actions);
    }

    private async Task<RecipeCreationResult> CreateTimerGroupAsync(
        ITimerGroupActionRecipe recipe,
        RecipeCreationRequest request,
        string actionName,
        string queueName,
        Dictionary<string, string> parameters)
    {
        var (timerGroup, actions) = await PrepareTimerGroupAsync(recipe, actionName, queueName, parameters);

        var warnings = new List<string>();
        var createdQueue = await CreateQueueIfRequestedAsync(request.NewQueue);
        var timerGroupCreated = false;
        var createdActions = new List<ActionType>();
        try
        {
            await autoTimers.AddTimerGroup(timerGroup);
            timerGroupCreated = true;
            foreach (var action in actions)
            {
                action.Group = request.GroupName;
                createdActions.Add(await actionService.CreateActionAsync(action));
            }
        }
        catch
        {
            foreach (var created in createdActions)
                await RollBackAsync($"Action '{created.Name}'", () => actionService.DeleteActionAsync(created.Id), warnings);
            if (timerGroupCreated)
                await RollBackAsync($"Timer group '{timerGroup.Name}'", () => autoTimers.DeleteTimerGroup(timerGroup), warnings);
            if (createdQueue)
                await RollBackAsync($"Queue '{queueName}'", () => queueManager.DeleteQueueAsync(queueName), warnings);
            throw;
        }

        await TagAsync(createdActions.Select(action => action.Id), recipe.Id, parameters, warnings);
        var first = await actionService.GetActionByIdAsync(createdActions[0].Id) ?? createdActions[0];
        return new RecipeCreationResult(first, $"Created timer group '{timerGroup.Name}' with {createdActions.Count} announcement actions.", warnings);
    }

    private async Task<RecipeCreationResult> CreateRaffleAsync(
        IRaffleSetupActionRecipe recipe,
        RecipeCreationRequest request,
        string queueName,
        Dictionary<string, string> parameters)
    {
        var raffleRequest = recipe.BuildRequest(request.GroupName, queueName, parameters);
        var warnings = new List<string>();
        var createdQueue = await CreateQueueIfRequestedAsync(request.NewQueue);
        RaffleSetupResult result;
        try
        {
            result = await raffleSetupService.CreateAsync(raffleRequest);
            if (!result.Success)
                throw new RecipeCreationException(result.Errors.Count > 0 ? string.Join(" ", result.Errors) : "No raffle actions were created.");
        }
        catch
        {
            if (createdQueue)
                await RollBackAsync($"Queue '{queueName}'", () => queueManager.DeleteQueueAsync(queueName), warnings);
            throw;
        }

        var actionIds = new[] { result.JoinActionId, result.StartActionId, result.EndActionId }
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToList();
        await TagAsync(actionIds, recipe.Id, parameters, warnings);
        var firstId = result.StartActionId ?? result.JoinActionId ?? result.EndActionId;
        var first = firstId.HasValue ? await actionService.GetActionByIdAsync(firstId.Value) : null;
        if (first == null)
            throw new RecipeCreationException("Created raffle action could not be loaded.");
        return new RecipeCreationResult(
            first,
            $"Created timed raffle '{result.RaffleKey}' with join command !{result.JoinCommandName} and start command !{result.StartCommandName}.",
            warnings);
    }

    private static TriggerType CloneTrigger(TriggerType trigger) => new()
    {
        Name = trigger.Name,
        Type = trigger.Type,
        Configuration = trigger.Configuration,
        Enabled = true,
        CommandId = trigger.CommandId,
        DefaultCommandId = trigger.DefaultCommandId,
        KeywordId = trigger.KeywordId,
        TimerGroupId = trigger.TimerGroupId
    };
}
