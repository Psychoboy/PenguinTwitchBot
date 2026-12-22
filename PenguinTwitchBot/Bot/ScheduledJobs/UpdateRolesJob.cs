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
                await viewerFeature.UpdateRoles();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Updating roles from Twitch failed.");
            }
        }
    }
}
