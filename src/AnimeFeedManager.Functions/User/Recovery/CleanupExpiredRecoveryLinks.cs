using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Features.User.Recovery.Events;
using AnimeFeedManager.Features.User.Recovery.Storage.Stores;

namespace AnimeFeedManager.Functions.User.Recovery;

public class CleanupExpiredRecoveryLinks
{
    private static readonly ActivitySource Source = new(Telemetry.UserRecoverySource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly ILogger<CleanupExpiredRecoveryLinks> _logger;

    public CleanupExpiredRecoveryLinks(
        ITableClientFactory tableClientFactory,
        ILogger<CleanupExpiredRecoveryLinks> logger)
    {
        _tableClientFactory = tableClientFactory;
        _logger = logger;
    }

    [Function(nameof(CleanupExpiredRecoveryLinks))]
    public async Task Run(
        [QueueTrigger(RunRecoveryLinkCleanup.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        RunRecoveryLinkCleanup message, FunctionContext functionContext, CancellationToken token)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(RecoveryTelemetry.CleanupLinksSpan);
        await PasskeyRecovery.RemoveExpiredLinks(_tableClientFactory.TableStorageExpiredRecoveryLinksRemover(),
                DateTimeOffset.UtcNow, token)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(deleted => logger => logger.LogInformation(
                "(Manual) Recovery link cleanup deleted {recovery.deleted_count} expired links", deleted))
            .Complete(_logger);
    }

    [Function("ScheduledRecoveryLinkCleanup")]
    public async Task RunScheduled([TimerTrigger("%RecoveryLinkCleanupSchedule%")] TimerInfo timer,
        CancellationToken token)
    {
        using var activity = Source.StartActivity(RecoveryTelemetry.CleanupLinksSpan);
        await PasskeyRecovery.RemoveExpiredLinks(_tableClientFactory.TableStorageExpiredRecoveryLinksRemover(),
                DateTimeOffset.UtcNow, token)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(deleted => logger => logger.LogInformation(
                "(Scheduled) Recovery link cleanup deleted {recovery.deleted_count} expired links. Next run: {schedule.next_run}",
                deleted, timer.ScheduleStatus?.Next))
            .Complete(_logger);
    }
}
