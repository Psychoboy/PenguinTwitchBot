using PenguinTwitchBot.Bot.Core;
using Quartz;

namespace PenguinTwitchBot.Bot.ScheduledJobs
{
    [DisallowConcurrentExecution]
    public class SyncSubscribersJob(ISubscriptionTracker subscriptionTracker, ILogger<SyncSubscribersJob> logger) : IJob
    {
        public const string ForceSyncDataKey = "ForceSync";

        public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
        {
            var forceSync = context.MergedJobDataMap.ContainsKey(ForceSyncDataKey)
                && context.MergedJobDataMap.GetBoolean(ForceSyncDataKey);

            try
            {
                if (forceSync)
                {
                    if (subscriptionTracker.IsSyncInProgress)
                    {
                        logger.LogInformation("Skipping startup subscriber sync: a subscriber sync is already in progress.");
                        return;
                    }

                    logger.LogInformation("Running startup subscriber sync.");
                    await subscriptionTracker.SyncSubscribersFromTwitchAsync(cancellationToken);
                }
                else
                {
                    await subscriptionTracker.SyncSubscribersIfDisconnectedAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Normal shutdown
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Subscriber sync job failed.");
            }
        }
    }
}
