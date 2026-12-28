using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;

namespace PenguinTwitchBot.Bot.Actions.Variables.Triggers;

/// <summary>
/// Resolves variables for fishing-related triggers (catches, broken items, accidents, and tournaments).
/// </summary>
public class FishingTriggerVariableResolver : ITriggerVariableResolver
{
    public bool CanHandle(TriggerTypes triggerType) =>
        triggerType is TriggerTypes.FishCatch
            or TriggerTypes.FishingItemBroken
            or TriggerTypes.FishingAccident
            or TriggerTypes.FishingTournamentCatch
            or TriggerTypes.FishingTournamentStart
            or TriggerTypes.FishingTournamentEnd;

    public void ResolveVariables(
        TriggerType trigger,
        Dictionary<string, ActionVariableInfo> variables,
        string? sourcePrefix = null)
    {
        const string category = "Triggers";
        var triggerName = !string.IsNullOrWhiteSpace(trigger.Name) ? trigger.Name : trigger.Type.ToString();

        switch (trigger.Type)
        {
            case TriggerTypes.FishCatch:
            {
                var source = sourcePrefix != null ? $"{sourcePrefix} (Fishing Catch: {triggerName})" : $"Trigger: Fish Catch ({triggerName})";
                variables.SetVariable("User", "Chatter who caught the fish", source, category, "angler123");
                AddFish(variables, source, category);
                break;
            }

            case TriggerTypes.FishingItemBroken:
            {
                var source = sourcePrefix != null ? $"{sourcePrefix} (Fishing Broken Item: {triggerName})" : $"Trigger: Fishing Item Broken ({triggerName})";
                variables.SetVariable("User", "Chatter whose gear broke while fishing", source, category, "angler123");
                variables.SetVariable("broken_item_name", "Name of the broken fishing item", source, category, "Reinforced Rod");
                variables.SetVariable("broken_item_slot", "Equipment slot of the broken item", source, category, "Rod");
                variables.SetVariable("broken_item_shop_id", "Shop item ID of the broken item", source, category, "1");
                variables.SetVariable("broken_item_cost", "Gold purchase cost of the broken item", source, category, "250");
                variables.SetVariable("broken_item_replaced", "True if the item was automatically replaced", source, category, "true");
                variables.SetVariable("broken_items_count", "Total count of items broken during the attempt", source, category, "1");
                variables.SetVariable("broken_item_boost_id", "ID of the viewer's copy of the broken item", source, category, "1");
                AddFish(variables, source, category);
                break;
            }

            case TriggerTypes.FishingAccident:
            {
                var source = sourcePrefix != null ? $"{sourcePrefix} (Fishing Accident: {triggerName})" : $"Trigger: Fishing Accident ({triggerName})";
                variables.SetVariable("User", "Chatter who experienced the fishing accident", source, category, "angler123");
                variables.SetVariable("accident_type", "Type of fishing accident outcome", source, category, "SnappedLine");
                variables.SetVariable("accident_name", "Flavor name and description of the accident", source, category, "Line Snapped");
                variables.SetVariable("accident_reason", "Description of what caused the accident", source, category, "Tension too high");
                variables.SetVariable("accident_items_lost", "Comma-separated list of items lost in the accident", source, category, "Lure, Hook");
                variables.SetVariable("accident_gear", "Gear affected in the accident", source, category, "Rod");
                variables.SetVariable("accident_gold_lost", "Total gold lost as a result of the accident", source, category, "50");
                break;
            }

            case TriggerTypes.FishingTournamentCatch:
            {
                var source = sourcePrefix != null ? $"{sourcePrefix} (Tournament Catch: {triggerName})" : $"Trigger: Fishing Tournament Catch ({triggerName})";
                variables.SetVariable("User", "Chatter participating in the tournament", source, category, "angler123");
                AddFish(variables, source, category);
                variables.SetVariable("fishing_tournament_name", "Name of the active tournament", source, category, "Weekend Derby");
                variables.SetVariable("fishing_tournament_eligible", "True if catch satisfies tournament conditions", source, category, "true");
                variables.SetVariable("fishing_tournament_id", "ID of tournament", source, category, "1");
                variables.SetVariable("fishing_tournament_qualifying_names", "Names of qualifying tournaments matched by the catch", source, category, "Weekend Derby");
                variables.SetVariable("fishing_tournament_reward_qualifying", "True if the viewer is in a prize place, or within Qualifying Max Place Override if the trigger sets one", source, category, "true");
                variables.SetVariable("fishing_tournament_status", "Status of the first matching tournament", source, category, "Active");
                variables.SetVariable("fishing_tournament_enabled", "Whether the first matching tournament is enabled", source, category, "true");
                variables.SetVariable("fishing_tournament_primary_score_category", "How the first matching tournament is scored", source, category, "Largest");
                variables.SetVariable("fishing_tournament_match_count", "Number of tournaments the catch counts towards", source, category, "1");
                variables.SetVariable("fishing_tournament_ids", "IDs of every tournament the catch counts towards", source, category, "1,2");
                variables.SetVariable("fishing_tournament_names", "Names of every tournament the catch counts towards", source, category, "Weekend Derby, Trout Cup");
                variables.SetVariable("fishing_tournament_primary_score_categories", "How each matching tournament is scored", source, category, "Largest, MostGold");
                variables.SetVariable("fishing_tournament_qualifying", "true if the viewer has a place in any matching tournament", source, category, "true");
                variables.SetVariable("fishing_tournament_qualifying_rank", "The viewer's place in the first tournament they're ranked in", source, category, "2");
                variables.SetVariable("fishing_tournament_qualifying_match_count", "Number of matching tournaments the viewer is ranked in", source, category, "1");
                variables.SetVariable("fishing_tournament_qualifying_ids", "IDs of the matching tournaments the viewer is ranked in", source, category, "1");
                variables.SetVariable("fishing_tournament_reward_qualifying_match_count", "Number of tournaments where reward_qualifying is true", source, category, "1");
                variables.SetVariable("fishing_tournament_reward_qualifying_ids", "IDs of the tournaments where reward_qualifying is true", source, category, "1");
                variables.SetVariable("fishing_tournament_reward_qualifying_names", "Names of the tournaments where reward_qualifying is true", source, category, "Weekend Derby");
                variables.SetVariable("fishing_tournament_reward_qualifying_max_place", "Lowest place that counts: the last prize place, or Qualifying Max Place Override if the trigger sets one", source, category, "3");
                break;
            }

            case TriggerTypes.FishingTournamentStart:
            case TriggerTypes.FishingTournamentEnd:
            {
                var isEnd = trigger.Type == TriggerTypes.FishingTournamentEnd;
                var label = isEnd ? "Tournament End" : "Tournament Start";
                var source = sourcePrefix != null ? $"{sourcePrefix} ({label}: {triggerName})" : $"Trigger: {label} ({triggerName})";
                variables.SetVariable("fishing_tournament_id", "Database ID of the fishing tournament", source, category, "1");
                variables.SetVariable("fishing_tournament_name", "Name of the tournament", source, category, "Weekend Derby");
                variables.SetVariable("fishing_tournament_description", "Description of the tournament", source, category, "Catch the heaviest bass!");
                variables.SetVariable("fishing_tournament_status", "Current status of the tournament", source, category, isEnd ? "Completed" : "Active");
                variables.SetVariable("fishing_tournament_enabled", "Whether the tournament is enabled", source, category, isEnd ? "false" : "true");
                variables.SetVariable("fishing_tournament_primary_score_category", "Primary scoring criteria enum name", source, category, "Largest");
                variables.SetVariable("fishing_tournament_score_category_label", "Friendly scoring criteria label", source, category, "Largest Weight");
                variables.SetVariable("fishing_tournament_starts_at_utc", "Tournament start timestamp (UTC)", source, category, DateTime.UtcNow.ToString("O"));
                variables.SetVariable("fishing_tournament_ends_at_utc", "Tournament end timestamp (UTC)", source, category, DateTime.UtcNow.AddHours(2).ToString("O"));
                variables.SetVariable("fishing_tournament_eligible_fish_count", "Total count of eligible fish species", source, category, "3");
                variables.SetVariable("fishing_tournament_eligible_fish_names", "Comma-separated list of eligible fish species", source, category, "Bass, Trout, Salmon");
                variables.SetVariable("fishing_tournament_eligible_fish_preview", "First 3 eligible fish species", source, category, "Bass, Trout, Salmon");
                variables.SetVariable("fishing_tournament_eligible_fish_over_three", "True if more than 3 eligible fish species", source, category, "false");

                if (isEnd)
                {
                    variables.SetVariable("fishing_tournament_reward_winner_count", "Total number of rewarded winners", source, category, "3");
                    variables.SetVariable("fishing_tournament_reward_winner_names", "Comma-separated display names of tournament winners", source, category, "angler1, angler2, angler3");
                    variables.SetVariable("fishing_tournament_reward_winner_ids", "Comma-separated user IDs of tournament winners", source, category, "101,102,103");
                    variables.SetVariable("fishing_tournament_reward_summary", "Grouped per-placement reward summary", source, category, "#1 angler1 won 1B Coins + 20 Tickets");
                    variables.SetVariable("fishing_tournament_podium_summary", "Friendly podium summary with scores and rewards", source, category, "🥇 angler1 (42.50) won 1B Coins + 20 Tickets");
                    variables.SetVariable("fishing_tournament_end_message", "Customizable tournament-ended chat message", source, category, "🏆 Weekend Derby has ended! 🥇 angler1 (42.50) won 1B Coins");
                    variables.SetVariable("fishing_tournament_tts_podium", "TTS-friendly spoken podium summary", source, category, "First place goes to angler1, winning 1 billion Coins and 20 Tickets.");
                    variables.SetVariable("fishing_tournament_tts_message", "Customizable TTS-friendly tournament-ended message", source, category, "Weekend Derby has ended! First place goes to angler1, winning 1 billion Coins.");
                    variables.SetVariable("fishing_tournament_first_user", "1st place display name", source, category, "angler1");
                    variables.SetVariable("fishing_tournament_first_score", "1st place formatted score", source, category, "42.50");
                    variables.SetVariable("fishing_tournament_first_rewards", "1st place combined rewards", source, category, "1B Coins + 20 Tickets");
                    variables.SetVariable("fishing_tournament_second_user", "2nd place display name", source, category, "angler2");
                    variables.SetVariable("fishing_tournament_second_score", "2nd place formatted score", source, category, "31.20");
                    variables.SetVariable("fishing_tournament_second_rewards", "2nd place combined rewards", source, category, "500M Coins");
                    variables.SetVariable("fishing_tournament_third_user", "3rd place display name", source, category, "angler3");
                    variables.SetVariable("fishing_tournament_third_score", "3rd place formatted score", source, category, "18.90");
                    variables.SetVariable("fishing_tournament_third_rewards", "3rd place combined rewards", source, category, "250M Coins");
                }
                break;
            }
        }
    }

    private static void AddFish(Dictionary<string, ActionVariableInfo> variables, string source, string category)
    {
        variables.SetVariable("fish_type", "Name of the caught fish species", source, category, "Rainbow Trout");
        variables.SetVariable("fish_type_id", "Database ID of the fish species", source, category, "1");
        variables.SetVariable("fish_weight", "Weight of the caught fish in lbs/kg", source, category, "4.2");
        variables.SetVariable("fish_gold", "Gold value awarded for the catch", source, category, "150");
        variables.SetVariable("fish_rarity", "Rarity tier of the catch", source, category, "Rare");
        variables.SetVariable("fish_stars", "Star quality rating of the catch", source, category, "2");
        variables.SetVariable("fish_categories", "Categories assigned to the caught fish", source, category, "River, Freshwater");
        variables.SetVariable("fish_person_user_id", "Twitch UserId of the person, if the fish is a moderator, VIP or subscriber; empty otherwise", source, category, "12345678");
        variables.SetVariable("fish_person_role", "moderator, vip or subscriber if the fish is a person; empty otherwise", source, category, "vip");
        variables.SetVariable("fish_is_pb", "true if it is a personal best", source, category, "true");
        variables.SetVariable("fish_is_new_species", "true if the viewer had never caught one", source, category, "false");
        variables.SetVariable("fish_is_server_record", "true if it is a channel record", source, category, "false");
        variables.SetVariable("fish_is_extra_catch", "true if it is the bonus fish from a Double Catch", source, category, "false");
        variables.SetVariable("fish_eaten_name", "Fish a Predator ate; empty for other catches", source, category, "Minnow");
        variables.SetVariable("fish_eaten_rarity", "Rarity of the fish a Predator ate; empty for other catches", source, category, "Common");
        variables.SetVariable("fish_points_awarded", "Points awarded for the catch", source, category, "+50 Points");
    }
}
