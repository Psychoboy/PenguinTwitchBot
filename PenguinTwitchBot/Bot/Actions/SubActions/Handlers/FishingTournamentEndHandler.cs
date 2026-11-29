using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class FishingTournamentEndHandler(IFishingService fishingService) : SubActionHandlerBase<FishingTournamentEndType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.FishingTournamentEnd;

        protected override async Task<SubActionResult> ExecuteTypedAsync(FishingTournamentEndType tournamentEnd, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var tournament = await fishingService.EndFishingTournament(tournamentEnd.TournamentId);
            FishingTournamentSubActionVariableWriter.Write(variables, tournament, tournament != null);

            if (tournament == null)
            {
                return SubActionResult.Failure(tournamentEnd, "No fishing tournament found with ID: {TournamentId}", tournamentEnd.TournamentId);
            }
            return SubActionResult.Completed();
        }
    }
}