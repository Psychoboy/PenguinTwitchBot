using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PenguinTwitchBot.Bot.Actions.Variables.Triggers;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Bot.Actions.Variables;

/// <summary>
/// Resolves available template variables for actions and subactions.
/// Deduplicates variables case-insensitively while tracking overwrite precedence.
/// </summary>
public class ActionVariableResolver(
    IServiceScopeFactory scopeFactory,
    ILogger<ActionVariableResolver> logger,
    IServiceBackbone? serviceBackbone = null,
    IEnumerable<ITriggerVariableResolver>? triggerResolvers = null) : IActionVariableResolver
{
    private const int MaxCallerDepth = 5;
    private readonly IReadOnlyList<ITriggerVariableResolver> _triggerResolvers =
        (triggerResolvers?.ToList() ?? GetDefaultTriggerResolvers());

    public async Task<List<ActionVariableInfo>> ResolveVariablesAsync(
        Guid? currentActionId,
        IEnumerable<TriggerType>? triggers,
        IEnumerable<SubActionType>? previousSubActions,
        bool isCatchSubAction = false,
        HashSet<Guid>? visitedActionIds = null)
    {
        var variables = new Dictionary<string, ActionVariableInfo>(StringComparer.OrdinalIgnoreCase);
        visitedActionIds ??= new HashSet<Guid>();

        if (currentActionId.HasValue && currentActionId.Value != Guid.Empty)
        {
            visitedActionIds.Add(currentActionId.Value);
        }

        // 1. Built-in System Global Variables
        ResolveSystemVariables(variables);

        // 2. Caller Actions (via ExecuteAction)
        if (currentActionId.HasValue && currentActionId.Value != Guid.Empty)
        {
            List<ActionType>? allActions = null;
            try
            {
                using var scope = scopeFactory.CreateScope();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                allActions = await unitOfWork.Actions.GetAllWithDetailsAsync();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to load actions for caller action variable resolution");
            }

            if (allActions != null && allActions.Count > 0)
            {
                ResolveCallerActions(currentActionId.Value, variables, visitedActionIds, allActions, depth: 1);
            }
        }

        // 4. Triggers for the current action
        if (triggers != null)
        {
            foreach (var trigger in triggers)
            {
                ResolveTriggerVariables(trigger, variables);
            }
        }

        // 5. Preceding Subactions
        if (previousSubActions != null)
        {
            var stepIndex = 1;
            foreach (var subAction in previousSubActions)
            {
                ResolveSubActionVariables(subAction, variables, $"Step {stepIndex}");
                stepIndex++;
            }
        }

        // 6. Catch Block Variables
        if (isCatchSubAction)
        {
            variables.SetVariable(
                "ActionErrorMessage",
                "Error message that caused execution to enter the Catch block",
                "Catch Handler",
                "Catch Block",
                "SubAction failed: Connection timeout");
        }

        // 7. Math Helper
        variables.SetVariable(
            "$math()$",
            "Evaluate arithmetic expressions: $math(expression)$, e.g. $math(%points% + 10)$",
            "System Helper",
            "Special",
            "$math(2 + 2)$");

        return variables.Values
            .OrderBy(v => GetCategoryOrder(v.Category))
            .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static int GetCategoryOrder(string category) => category switch
    {
        "Previous Steps" => 1,
        "Triggers" => 2,
        "Caller Actions" => 3,
        "Catch Block" => 4,
        "System" => 5,
        "Special" => 6,
        _ => 7
    };

    private void ResolveSystemVariables(Dictionary<string, ActionVariableInfo> variables)
    {
        var streamerName = serviceBackbone?.BroadcasterName ?? "Streamer";
        var botName = serviceBackbone?.BotName ?? "Bot";

        variables.SetVariable("bot", "The bot account user name", "System Global", "System", botName);
        variables.SetVariable("streamer", "The streamer / broadcaster channel name", "System Global", "System", streamerName);
        variables.SetVariable("user", "User or initiator of the event/action (defaults to streamer if no trigger user)", "System Global", "System", streamerName);
        variables.SetVariable("date", "Current local date formatted for the local culture", "System Global", "System", DateTime.Now.ToShortDateString());
        variables.SetVariable("time", "Current local time formatted for the local culture with seconds", "System Global", "System", DateTime.Now.ToLongTimeString());
        variables.SetVariable("ticks", "Current system timestamp ticks", "System Global", "System", DateTime.UtcNow.Ticks.ToString());
        variables.SetVariable("random", "Random integer between 1 and 100", "System Global", "System", "42");
        variables.SetVariable("ViewersContext", "XML block containing broadcaster, bot, caller, active chatters by role, and rich profiles for mentioned viewers for AI context", "System Global", "System", "<channel_context>...</channel_context>");
        variables.SetVariable("ChannelContext", "Alias for %ViewersContext% providing channel roles and viewer context for AI", "System Global", "System", "<channel_context>...</channel_context>");
        variables.SetVariable("MentionedViewers", "XML block containing rich profiles (roles, title, points, ranks) for viewers mentioned in the prompt/arguments", "System Global", "System", "<mentioned_viewers>...</mentioned_viewers>");
        variables.SetVariable("ActiveViewers", "Comma-separated list of currently active chatters", "System Global", "System", "mod_user, vip_user, regular_viewer");
    }

    private void ResolveCallerActions(
        Guid targetActionId,
        Dictionary<string, ActionVariableInfo> variables,
        HashSet<Guid> visitedActionIds,
        List<ActionType> allActions,
        int depth)
    {
        if (depth > MaxCallerDepth) return;

        try
        {
            var callers = FindCallerActions(targetActionId, allActions);

            foreach (var (callerAction, execSubAction, subActionIdx) in callers)
            {
                if (callerAction.Id == Guid.Empty || !visitedActionIds.Add(callerAction.Id))
                {
                    continue; // Skip already visited caller action to prevent loops
                }

                var callerLabel = $"Caller: {callerAction.Name}";

                // 1. Caller trigger variables
                if (callerAction.Triggers != null)
                {
                    foreach (var trigger in callerAction.Triggers)
                    {
                        ResolveTriggerVariables(trigger, variables, callerLabel);
                    }
                }

                // 2. Caller subactions preceding the ExecuteAction call
                if (callerAction.SubActions != null)
                {
                    for (int i = 0; i < subActionIdx && i < callerAction.SubActions.Count; i++)
                    {
                        ResolveSubActionVariables(callerAction.SubActions[i], variables, $"{callerLabel} Step {i + 1}", "Caller Actions");
                    }
                }

                // 3. Arguments passed via ExecuteAction
                variables.SetVariable("Args", "Arguments passed from caller action", callerLabel, "Caller Actions", "caller arguments");
                variables.SetVariable("TargetUser", "Target user specified by caller action", callerLabel, "Caller Actions", "TargetViewer");

                // Recursively check callers of the caller
                ResolveCallerActions(callerAction.Id, variables, visitedActionIds, allActions, depth + 1);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to resolve caller actions for Action ID {ActionId}", targetActionId);
        }
    }

    private static List<(ActionType CallerAction, ExecuteActionType ExecSubAction, int SubActionIndex)> FindCallerActions(
        Guid targetActionId,
        IEnumerable<ActionType> allActions)
    {
        var result = new List<(ActionType CallerAction, ExecuteActionType ExecSubAction, int SubActionIndex)>();

        foreach (var action in allActions)
        {
            if (action.SubActions != null)
            {
                for (int i = 0; i < action.SubActions.Count; i++)
                {
                    if (ContainsExecuteAction(action.SubActions[i], targetActionId, out var matchingExec) && matchingExec != null)
                    {
                        result.Add((action, matchingExec, i));
                    }
                }
            }

            if (action.CatchSubActions != null)
            {
                for (int i = 0; i < action.CatchSubActions.Count; i++)
                {
                    if (ContainsExecuteAction(action.CatchSubActions[i], targetActionId, out var matchingExec) && matchingExec != null)
                    {
                        result.Add((action, matchingExec, action.SubActions?.Count ?? 0));
                    }
                }
            }
        }

        return result;
    }

    private static bool ContainsExecuteAction(
        SubActionType subAction,
        Guid targetActionId,
        out ExecuteActionType? matchingExec)
    {
        if (subAction is ExecuteActionType exec && exec.ActionId == targetActionId)
        {
            matchingExec = exec;
            return true;
        }

        if (subAction is LogicIfElseType ifElse)
        {
            if (ifElse.TrueSubActions != null)
            {
                foreach (var s in ifElse.TrueSubActions)
                {
                    if (ContainsExecuteAction(s, targetActionId, out matchingExec))
                        return true;
                }
            }

            if (ifElse.FalseSubActions != null)
            {
                foreach (var s in ifElse.FalseSubActions)
                {
                    if (ContainsExecuteAction(s, targetActionId, out matchingExec))
                        return true;
                }
            }
        }

        matchingExec = null;
        return false;
    }

    private void ResolveTriggerVariables(
        TriggerType trigger,
        Dictionary<string, ActionVariableInfo> variables,
        string? sourcePrefix = null)
    {
        var resolver = _triggerResolvers.FirstOrDefault(r => r.CanHandle(trigger.Type));
        if (resolver != null)
        {
            resolver.ResolveVariables(trigger, variables, sourcePrefix);
        }
        else
        {
            var triggerName = !string.IsNullOrWhiteSpace(trigger.Name) ? trigger.Name : trigger.Type.ToString();
            var source = sourcePrefix != null ? $"{sourcePrefix} ({triggerName})" : $"Trigger: {triggerName}";
            variables.SetVariable("User", "The user or initiator triggering this action", source, "Triggers", "viewer");
        }
    }

    private static void ResolveSubActionVariables(
        SubActionType subAction,
        Dictionary<string, ActionVariableInfo> variables,
        string source,
        string category = "Previous Steps")
    {
        if (!subAction.Enabled) return;

        switch (subAction)
        {
            case MultiCounterType counter:
                if (!string.IsNullOrWhiteSpace(counter.Name))
                {
                    variables.SetVariable($"counter_{counter.Name}", $"Current value of the '{counter.Name}' counter", source, category, "10");
                }
                variables.SetVariable("counter_value", "Value of the counter after this step", source, category, "10");
                variables.SetVariable("counter_old_value", "Value of the counter before this step", source, category, "9");
                variables.SetVariable("counter_name", "Name of the counter", source, category, "deaths");
                variables.SetVariable("counter_display_name", "Display name of the counter", source, category, "Deaths");
                variables.SetVariable("counter_operation", "What the step did", source, category, "increment");
                variables.SetVariable("counter_success", "true if the viewer was allowed to change it", source, category, "true");
                if (!string.IsNullOrWhiteSpace(counter.DestinationVariable))
                {
                    variables.SetVariable(counter.DestinationVariable, $"Destination variable containing '{counter.Name}' counter value", source, category, "10");
                }
                break;

            case SetVariableType setVar:
                if (!string.IsNullOrWhiteSpace(setVar.Text))
                {
                    variables.SetVariable(setVar.Text, "Variable assigned by Set Variable subaction", source, category, setVar.Value);
                }
                break;

            case GetGlobalVariableType getGlobalVar:
                var targetName = !string.IsNullOrWhiteSpace(getGlobalVar.TargetVariableName)
                    ? getGlobalVar.TargetVariableName
                    : getGlobalVar.Text;
                if (!string.IsNullOrWhiteSpace(targetName))
                {
                    var globalName = getGlobalVar.Text;
                    var desc = !string.IsNullOrWhiteSpace(globalName)
                        ? $"Value retrieved from global variable '{globalName}'"
                        : "Value retrieved from global variable";
                    variables.SetVariable(targetName, desc, source, category, "SavedValue");
                }
                break;

            case RandomIntType:
                variables.SetVariable("random_int", "Generated random integer", source, category, "42");
                break;

            case CurrentTimeType:
                variables.SetVariable("current_time", "Current time", source, category, DateTime.Now.ToString("h:mm:ss tt"));
                break;

            case UptimeType:
                variables.SetVariable("Uptime", "Current stream uptime (e.g. 02:15:30 or Offline)", source, category, "02:15:30");
                break;

            case FollowAgeType:
                variables.SetVariable("followage", "How long the viewer has followed, as a sentence", source, category, "penguin_fan has been following since Monday, January 5, 2026 (30 days ago).");
                variables.SetVariable("followage_date", "Date the viewer followed, or N/A", source, category, "Monday, January 5, 2026");
                break;

            case WatchTimeType:
                variables.SetVariable("watch_time", "Viewer stream watch time string", source, category, "45 hours");
                break;

            case CheckPointsType:
                variables.SetVariable("TargetPoints", "Loyalty point balance of user", source, category, "1500");
                variables.SetVariable("TargetPointsFormatted", "Formatted point balance with commas", source, category, "1,500");
                break;

            case ManagePointsType:
                variables.SetVariable("ManagePointsAmount", "Rounded amount applied by Manage Points", source, category, "25");
                break;

            case GiveawayPrizeType:
                variables.SetVariable("Prize", "Name of the active giveaway prize", source, category, "Steam Gift Card");
                break;

            case ExternalApiType:
                variables.SetVariable("ExternalApiResponse", "Raw string response payload from external API", source, category, "{\"status\":\"ok\"}");
                break;

            case OpenAiType openAi:
                var targetVar = !string.IsNullOrWhiteSpace(openAi.ResponseVariableName) ? openAi.ResponseVariableName : "AiResponse";
                variables.SetVariable(targetVar, "Generated AI text response from OpenAI", source, category, "Hello from the AI!");
                break;

            case FishingType:
                variables.SetVariable("fish_type", "Name of the caught fish", source, category, "Largemouth Bass");
                variables.SetVariable("fish_type_id", "ID of the caught fish", source, category, "1");
                variables.SetVariable("fish_weight", "Weight of the caught fish", source, category, "5.4");
                variables.SetVariable("fish_gold", "Gold earned for the catch", source, category, "220");
                variables.SetVariable("fish_rarity", "Rarity of the caught fish", source, category, "Rare");
                variables.SetVariable("fish_stars", "Star rating of the catch", source, category, "2");
                variables.SetVariable("fish_categories", "Categories of the caught fish", source, category, "River, Freshwater");
                variables.SetVariable("fish_person_user_id", "Twitch UserId of the person, if the fish is a moderator, VIP or subscriber; empty otherwise", source, category, "12345678");
                variables.SetVariable("fish_person_role", "moderator, vip or subscriber if the fish is a person; empty otherwise", source, category, "vip");
                variables.SetVariable("fish_points_awarded", "Points awarded for the catch", source, category, "+50 Points");
                variables.SetVariable("fish_is_pb", "true if it is a personal best", source, category, "true");
                variables.SetVariable("fish_is_new_species", "true if the viewer had never caught one", source, category, "false");
                variables.SetVariable("fish_is_server_record", "true if it is a channel record", source, category, "false");
                variables.SetVariable("fish_is_extra_catch", "true if it is a bonus fish from the same cast", source, category, "false");
                variables.SetVariable("fish_eaten_name", "Fish the catch ate on the line, if a bigger fish took it", source, category, "Minnow");
                variables.SetVariable("fish_eaten_rarity", "Rarity of the eaten fish", source, category, "Common");
                variables.SetVariable("fish_summary", "Summary of every cast in this step", source, category, "Largemouth Bass, Trout");
                variables.SetVariable("fish_catch_count", "Fish caught by this step", source, category, "2");
                variables.SetVariable("fish_extra_catch_count", "Bonus fish caught by this step", source, category, "0");
                variables.SetVariable("fish_accident_count", "Accidents during this step", source, category, "0");
                variables.SetVariable("fish_total_gold", "Gold earned by this step", source, category, "370");
                variables.SetVariable("fish_total_weight", "Total weight caught by this step", source, category, "9.6");
                variables.SetVariable("fish_total_points_awarded", "Points awarded by this step", source, category, "+100 Points");
                variables.SetVariable("fish_best_name", "Best fish caught by this step", source, category, "Largemouth Bass");
                variables.SetVariable("fish_best_rarity", "Rarity of the best fish", source, category, "Rare");
                variables.SetVariable("fish_best_stars", "Star rating of the best fish", source, category, "2");
                variables.SetVariable("fish_best_gold", "Gold earned for the best fish", source, category, "220");
                break;

            case FishingTournamentEligibleCatchType:
                variables.SetVariable("fishing_tournament_eligible", "True if catch is eligible for an active tournament", source, category, "true");
                variables.SetVariable("fishing_tournament_id", "Matching tournament ID", source, category, "1");
                variables.SetVariable("fishing_tournament_name", "Matching tournament name", source, category, "Derby");
                variables.SetVariable("fishing_tournament_qualifying", "True if catch placed in qualifying rank", source, category, "true");
                variables.SetVariable("fishing_tournament_match_count", "Number of matching tournaments", source, category, "1");
                variables.SetVariable("fishing_tournament_status", "Status of the first matching tournament", source, category, "Active");
                variables.SetVariable("fishing_tournament_enabled", "Whether the first matching tournament is enabled", source, category, "true");
                variables.SetVariable("fishing_tournament_primary_score_category", "How the first matching tournament is scored", source, category, "Largest");
                variables.SetVariable("fishing_tournament_ids", "IDs of every tournament the catch counts towards", source, category, "1,2");
                variables.SetVariable("fishing_tournament_names", "Names of every tournament the catch counts towards", source, category, "Weekend Derby, Trout Cup");
                variables.SetVariable("fishing_tournament_primary_score_categories", "How each matching tournament is scored", source, category, "Largest, MostGold");
                variables.SetVariable("fishing_tournament_qualifying_rank", "The viewer's place in the first tournament they qualify in", source, category, "2");
                variables.SetVariable("fishing_tournament_qualifying_match_count", "Number of tournaments the viewer has a qualifying place in", source, category, "1");
                variables.SetVariable("fishing_tournament_qualifying_ids", "IDs of the tournaments the viewer has a qualifying place in", source, category, "1");
                variables.SetVariable("fishing_tournament_qualifying_names", "Names of the tournaments the viewer has a qualifying place in", source, category, "Weekend Derby");
                variables.SetVariable("fishing_tournament_qualifying_max_place", "Lowest place that still counts as qualifying", source, category, "3");
                break;

            case FishingTournamentStartType or FishingTournamentEndType:
                variables.SetVariable("fishing_tournament_success", "true if the step worked", source, category, "true");
                variables.SetVariable("fishing_tournament_found", "true if the tournament exists", source, category, "true");
                variables.SetVariable("fishing_tournament_id", "Tournament ID", source, category, "1");
                variables.SetVariable("fishing_tournament_name", "Tournament name", source, category, "Weekend Derby");
                variables.SetVariable("fishing_tournament_status", "Tournament status after this step", source, category, "Active");
                variables.SetVariable("fishing_tournament_enabled", "Whether the tournament is enabled", source, category, "true");
                variables.SetVariable("fishing_tournament_primary_score_category", "How the tournament is scored", source, category, "Largest");
                if (subAction is FishingTournamentStartType)
                {
                    variables.SetVariable("fishing_tournament_started_from_template", "true if a copy of the tournament was started", source, category, "false");
                }
                break;

            case FishingQuickTournamentType:
                variables.SetVariable("fishing_tournament_id", "Tournament ID", source, category, "1");
                variables.SetVariable("fishing_tournament_name", "Tournament name", source, category, "Quick Tournament");
                variables.SetVariable("fishing_tournament_duration", "How long the tournament runs, in minutes", source, category, "15");
                break;

            case FishingFrenzyType:
                variables.SetVariable("fishing_frenzy_active", "true after starting a frenzy, false after stopping one", source, category, "true");
                variables.SetVariable("fishing_frenzy_name", "Name of the frenzy (set when starting one)", source, category, "Fishing Frenzy");
                variables.SetVariable("fishing_frenzy_ends_utc", "When the frenzy ends, in UTC (set when starting one)", source, category, "2026-10-23T12:30:00.0000000Z");
                break;

            case FishingModifyType:
                variables.SetVariable("modified_target_type", "Fish or ShopItem", source, category, "Fish");
                variables.SetVariable("modified_fish_id", "ID of the changed fish (fish only)", source, category, "1");
                variables.SetVariable("modified_fish_name", "Name of the changed fish (fish only)", source, category, "Rainbow Trout");
                variables.SetVariable("modified_fish_gold", "Base gold value after the change (fish only)", source, category, "150");
                variables.SetVariable("modified_fish_rarity", "Rarity after the change (fish only)", source, category, "Rare");
                variables.SetVariable("modified_fish_enabled", "true if the fish is enabled (fish only)", source, category, "true");
                variables.SetVariable("modified_shop_item_id", "ID of the changed item (shop items only)", source, category, "1");
                variables.SetVariable("modified_shop_item_name", "Name of the changed item (shop items only)", source, category, "Reinforced Rod");
                variables.SetVariable("modified_shop_item_cost", "Cost after the change (shop items only)", source, category, "250");
                variables.SetVariable("modified_shop_item_boost_type", "First boost (shop items only)", source, category, "GeneralRarityBoost");
                variables.SetVariable("modified_shop_item_boost_amount", "Amount of the first boost (shop items only)", source, category, "0.25");
                variables.SetVariable("modified_shop_item_boost_type2", "Second boost, or None (shop items only)", source, category, "None");
                variables.SetVariable("modified_shop_item_boost_amount2", "Amount of the second boost (shop items only)", source, category, "0");
                variables.SetVariable("modified_shop_item_boost_type3", "Third boost, or None (shop items only)", source, category, "None");
                variables.SetVariable("modified_shop_item_boost_amount3", "Amount of the third boost (shop items only)", source, category, "0");
                variables.SetVariable("modified_shop_item_equipment_slot", "Equipment slot, or None (shop items only)", source, category, "Rod");
                variables.SetVariable("modified_shop_item_max_uses", "Number of uses, or Unlimited (shop items only)", source, category, "50");
                variables.SetVariable("modified_shop_item_admin_only", "true if only admins can give it (shop items only)", source, category, "false");
                variables.SetVariable("modified_shop_item_enabled", "true if the item is enabled (shop items only)", source, category, "true");
                break;

            case CreditsMarkStartType:
                variables.SetVariable("creditsCheckpointUtc", "Time the credits start point was marked, in UTC", source, category, "2026-10-23T12:00:00.0000000Z");
                break;

            case PointCommandType:
                variables.SetVariable("TotalPoints", "The viewer's points after an add, get or set command. Only set when Respond in Chat is off", source, category, "1500");
                variables.SetVariable("AmountAdded", "Points given by an add command. Only set when Respond in Chat is off", source, category, "100");
                break;

            case RaffleStartType or RaffleEnterType or RaffleGetEntryCountType or RaffleSetTotalAwardType or RaffleSetWinnerCountType or RaffleEndType:
                variables.SetVariable("raffle_success", "true if the step worked", source, category, "true");
                variables.SetVariable("raffle_status", "What happened, such as why an entry was refused", source, category, "Joined");
                variables.SetVariable("raffle_key", "Raffle key", source, category, "main");
                variables.SetVariable("raffle_name", "Raffle name", source, category, "Friday raffle");
                variables.SetVariable("raffle_join_command", "Command viewers use to join", source, category, "join");
                variables.SetVariable("raffle_point_game", "Game whose point type is awarded", source, category, "raffle");
                variables.SetVariable("raffle_is_active", "true while the raffle is open", source, category, "true");
                variables.SetVariable("raffle_entry_count", "Number of viewers entered", source, category, "42");
                variables.SetVariable("raffle_winner_count", "Number of winners to draw", source, category, "1");
                variables.SetVariable("raffle_total_award", "Points shared between the winners", source, category, "1000");
                variables.SetVariable("raffle_username", "Viewer who entered", source, category, "penguin_fan");
                variables.SetVariable("raffle_joined", "true if this viewer was entered", source, category, "true");
                variables.SetVariable("raffle_already_entered", "true if the viewer was already in", source, category, "false");
                variables.SetVariable("raffle_each_award", "Points each winner gets", source, category, "1000");
                variables.SetVariable("raffle_awarded_total", "Points awarded in total", source, category, "1000");
                variables.SetVariable("raffle_resolved_winner_count", "Number of winners drawn", source, category, "1");
                variables.SetVariable("raffle_has_entries", "true if anyone entered", source, category, "true");
                variables.SetVariable("raffle_winners", "Names of all winners", source, category, "penguin_fan");
                if (subAction is RaffleEndType)
                {
                    variables.SetVariable("raffle_winner_1", "First winner. Also raffle_winner_2 and so on", source, category, "penguin_fan");
                }
                break;

            case SelectRandomViewersType selectViewers:
                variables.SetVariable("selected_viewer_count", "Number of viewers picked", source, category, "2");
                for (var i = 1; i <= Math.Min(selectViewers.ViewerCount, 10); i++)
                {
                    variables.SetVariable($"selected_viewer_{i}", $"Random viewer {i}", source, category, $"viewer_{i}");
                }
                break;

            case LogicIfElseType ifElse:
                // Explore subactions inside both True and False branches
                if (ifElse.TrueSubActions != null)
                {
                    int trueIdx = 1;
                    foreach (var trueSub in ifElse.TrueSubActions)
                    {
                        ResolveSubActionVariables(trueSub, variables, $"{source} (True Branch Step {trueIdx})", category);
                        trueIdx++;
                    }
                }
                if (ifElse.FalseSubActions != null)
                {
                    int falseIdx = 1;
                    foreach (var falseSub in ifElse.FalseSubActions)
                    {
                        ResolveSubActionVariables(falseSub, variables, $"{source} (False Branch Step {falseIdx})", category);
                        falseIdx++;
                    }
                }
                break;
        }
    }

    private static IReadOnlyList<ITriggerVariableResolver> GetDefaultTriggerResolvers() =>
    [
        new CommandTriggerVariableResolver(),
        new DefaultCommandTriggerVariableResolver(),
        new TwitchEventTriggerVariableResolver(),
        new FishingTriggerVariableResolver(),
        new TimerTriggerVariableResolver(),
        new MiscellaneousTriggerVariableResolver()
    ];
}
