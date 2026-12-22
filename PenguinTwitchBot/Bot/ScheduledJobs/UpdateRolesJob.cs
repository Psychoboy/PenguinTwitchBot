using PenguinTwitchBot.Bot.Commands.Features;
using Quartz;

namespace PenguinTwitchBot.Bot.ScheduledJobs
{
    [DisallowConcurrentExecution]
    public class UpdateRolesJob(IViewerFeature viewerFeature, ILogger<UpdateRolesJob> logger) : IJob
    {
        public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
        {
            try
            {
                var failed = await viewerFeature.UpdateRoles();
                if (failed.Count > 0)
                    logger.LogWarning("Update Roles couldn't get {Roles} from Twitch.", string.Join(", ", failed));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Updating roles from Twitch failed.");
            }
        }
    }
}
