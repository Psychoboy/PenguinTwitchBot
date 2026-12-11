using System.Text.Json;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using PenguinTwitchBot.Models.Actions;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Services;

public interface IActionPackageService
{
    Task<Result<ExportPackageResponse>> ExportAsync(ExportPackageRequest request);
    Task<Result<ImportPreviewResponse>> PreviewAsync(string? json);
    Task<Result<ImportExecuteResponse>> ExecuteImportAsync(ImportExecuteRequest request);
}

public sealed class ActionPackageService(
    IActionManagementService actionService,
    IActionCommandService actionCommandService,
    IActionKeywordService keywordService,
    IAutoTimers autoTimers,
    ICommandHandler commandHandler) : IActionPackageService
{
    private static readonly SemaphoreSlim ImportLock = new(1, 1);

    private static readonly JsonSerializerOptions PackageJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = new SubActionTypeResolver()
    };

    public async Task<Result<ExportPackageResponse>> ExportAsync(ExportPackageRequest request)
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
                return Result<ExportPackageResponse>.Fail("SelectedAction scope requires SelectedActionId.");
            }
            selected = all.Where(a => a.Id == request.SelectedActionId.Value).ToList();
        }
        else if (scope.Equals("SelectedGroup", StringComparison.OrdinalIgnoreCase))
        {
            if (request.SelectedGroup == null)
            {
                return Result<ExportPackageResponse>.Fail("SelectedGroup scope requires SelectedGroup.");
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
            return Result<ExportPackageResponse>.Fail($"Unknown export scope '{request.Scope}'. Expected AllActions, SelectedAction, or SelectedGroup.");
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

        return Result<ExportPackageResponse>.Ok(new ExportPackageResponse(fileName, json, selected.Count));
    }

    public async Task<Result<ImportPreviewResponse>> PreviewAsync(string? json)
    {
        var parsed = ParsePackage(json, "Failed to parse the package. Make sure it is a valid actions export.");
        if (!parsed.TryGetValue(out var package))
        {
            return Result<ImportPreviewResponse>.Fail(parsed.Error!);
        }

        var existing = await LoadExistingResourcesAsync();
        var plans = BuildResourcePlans(package, existing);

        var fileHasTriggers = package.IncludesTriggers ?? package.Actions.Any(a => a.Triggers?.Count > 0);
        var fileHasQueueNames = package.Actions.Any(a => !string.IsNullOrWhiteSpace(a.QueueName));
        var fileHasGroups = package.Actions.Any(a => a.Group != null);

        return Result<ImportPreviewResponse>.Ok(new ImportPreviewResponse(
            package.Actions.Count,
            DateTime.SpecifyKind(package.ExportedAt, DateTimeKind.Utc),
            fileHasTriggers,
            fileHasQueueNames,
            fileHasGroups,
            plans));
    }

    public async Task<Result<ImportExecuteResponse>> ExecuteImportAsync(ImportExecuteRequest request)
    {
        var parsed = ParsePackage(request.Json, "No actions found in package.");
        if (!parsed.TryGetValue(out var package))
        {
            return Result<ImportExecuteResponse>.Fail(parsed.Error!);
        }

        await ImportLock.WaitAsync();
        try
        {
            return await ExecuteImportCoreAsync(request, package);
        }
        finally
        {
            ImportLock.Release();
        }
    }

    private async Task<Result<ImportExecuteResponse>> ExecuteImportCoreAsync(ImportExecuteRequest request, ActionsImportExportPackage package)
    {
        var existing = await LoadExistingResourcesAsync();
        var decisionsByKey = new Dictionary<string, ImportResourceDecisionDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in request.Decisions ?? [])
        {
            if (d == null || string.IsNullOrWhiteSpace(d.ResourceType) || string.IsNullOrWhiteSpace(d.SourceName)) continue;
            decisionsByKey[$"{d.ResourceType}:{d.SourceName.Trim()}"] = d;
        }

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

            // Checked before anything is created so a conflict never leaves a partial import behind.
            var missingExisting = plans.FirstOrDefault(plan =>
                plan.ResourceType == "Command" &&
                ResolutionFor(plan, decisionsByKey).Equals("UseExisting", StringComparison.OrdinalIgnoreCase) &&
                !(plan.HasExisting && existing.Commands.ContainsKey(plan.SourceName)));
            if (missingExisting != null)
            {
                return Result<ImportExecuteResponse>.Fail(
                    $"Command '!{missingExisting.SourceName}' was selected as UseExisting, but it does not exist. Re-run preview or choose CreateNew.",
                    ErrorKind.Conflict);
            }

            foreach (var plan in plans)
            {
                decisionsByKey.TryGetValue(plan.Key, out var decision);
                var resolution = ResolutionFor(plan, decisionsByKey);
                var targetName = string.IsNullOrWhiteSpace(decision?.TargetName) ? plan.SuggestedTargetName : decision!.TargetName.Trim();

                try
                {
                    if (plan.ResourceType == "Command")
                    {
                        if (resolution.Equals("UseExisting", StringComparison.OrdinalIgnoreCase))
                        {
                            resolvedCommands[plan.SourceName] = existing.Commands[plan.SourceName];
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

        return Result<ImportExecuteResponse>.Ok(new ImportExecuteResponse(importedCount, relinkCount, errors));
    }

    private static Result<ActionsImportExportPackage> ParsePackage(string? json, string emptyMessage)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Result<ActionsImportExportPackage>.Fail("Select or paste an exported actions JSON file.");
        }

        ActionsImportExportPackage? package;
        try
        {
            package = JsonSerializer.Deserialize<ActionsImportExportPackage>(json, PackageJsonOptions);
        }
        catch (Exception ex)
        {
            return Result<ActionsImportExportPackage>.Fail($"Error reading package: {ex.Message}");
        }

        if (package?.Actions == null || package.Actions.Count == 0)
        {
            return Result<ActionsImportExportPackage>.Fail(emptyMessage);
        }

        for (var i = 0; i < package.Actions.Count; i++)
        {
            var action = package.Actions[i];
            if (action == null)
            {
                return Result<ActionsImportExportPackage>.Fail($"Action entry #{i + 1} is null.");
            }
            if (action.Triggers?.Any(t => t == null) == true ||
                action.SubActions?.Any(s => s == null) == true ||
                action.CatchSubActions?.Any(s => s == null) == true)
            {
                return Result<ActionsImportExportPackage>.Fail($"Action entry #{i + 1} contains a null trigger or sub-action.");
            }
        }

        return Result<ActionsImportExportPackage>.Ok(package);
    }

    private static string ResolutionFor(ImportResourcePlanDto plan, Dictionary<string, ImportResourceDecisionDto> decisionsByKey) =>
        decisionsByKey.TryGetValue(plan.Key, out var decision) && !string.IsNullOrWhiteSpace(decision.Resolution)
            ? decision.Resolution
            : plan.DefaultResolution;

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
