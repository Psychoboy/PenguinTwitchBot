using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class FishingTournamentStartHandler(IFishingService fishingService) : SubActionHandlerBase<FishingTournamentStartType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.FishingTournamentStart;

        protected override async Task<SubActionResult> ExecuteTypedAsync(FishingTournamentStartType tournamentStart, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var tournament = tournamentStart.CloneFromTemplate
                ? await fishingService.CloneAndStartFishingTournament(tournamentStart.TournamentId)
                : await fishingService.StartFishingTournament(tournamentStart.TournamentId);

            FishingTournamentSubActionVariableWriter.Write(variables, tournament, tournament != null);

            variables["fishing_tournament_started_from_template"] = tournamentStart.CloneFromTemplate.ToString().ToLowerInvariant();

            if (tournament == null)
            {
                return SubActionResult.Failure(tournamentStart, "No fishing tournament found with ID: {TournamentId}", tournamentStart.TournamentId);
            }
            return SubActionResult.Completed();
        }
    }
}