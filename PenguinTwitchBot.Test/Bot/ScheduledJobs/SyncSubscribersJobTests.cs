using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.ScheduledJobs;
using Quartz;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.ScheduledJobs;

public class SyncSubscribersJobTests
{
    private readonly ISubscriptionTracker _subscriptionTracker = Substitute.For<ISubscriptionTracker>();
    private readonly ILogger<SyncSubscribersJob> _logger = Substitute.For<ILogger<SyncSubscribersJob>>();

    [Fact]
    public async Task Execute_ScheduledRun_CallsSyncSubscribersIfDisconnectedAsync()
    {
        var context = Substitute.For<IJobExecutionContext>();
        context.MergedJobDataMap.Returns(new JobDataMap());

        var job = new SyncSubscribersJob(_subscriptionTracker, _logger);

        await job.Execute(context, CancellationToken.None);

        await _subscriptionTracker.Received(1).SyncSubscribersIfDisconnectedAsync(Arg.Any<CancellationToken>());
        await _subscriptionTracker.DidNotReceive().SyncSubscribersFromTwitchAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_StartupRun_CallsSyncSubscribersFromTwitchAsync()
    {
        var context = Substitute.For<IJobExecutionContext>();
        var dataMap = new JobDataMap
        {
            [SyncSubscribersJob.ForceSyncDataKey] = true
        };
        context.MergedJobDataMap.Returns(dataMap);

        var job = new SyncSubscribersJob(_subscriptionTracker, _logger);

        await job.Execute(context, CancellationToken.None);

        await _subscriptionTracker.Received(1).SyncSubscribersFromTwitchAsync(Arg.Any<CancellationToken>());
        await _subscriptionTracker.DidNotReceive().SyncSubscribersIfDisconnectedAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_StartupRun_WhenSyncAlreadyInProgress_Skips()
    {
        _subscriptionTracker.IsSyncInProgress.Returns(true);
        var context = Substitute.For<IJobExecutionContext>();
        var dataMap = new JobDataMap
        {
            [SyncSubscribersJob.ForceSyncDataKey] = true
        };
        context.MergedJobDataMap.Returns(dataMap);

        var job = new SyncSubscribersJob(_subscriptionTracker, _logger);

        await job.Execute(context, CancellationToken.None);

        await _subscriptionTracker.DidNotReceive().SyncSubscribersFromTwitchAsync(Arg.Any<CancellationToken>());
        await _subscriptionTracker.DidNotReceive().SyncSubscribersIfDisconnectedAsync(Arg.Any<CancellationToken>());
    }
}
