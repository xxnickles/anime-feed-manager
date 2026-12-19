using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

namespace AnimeFeedManager.Functions.User.EmailLinks;

public class CleanupExpiredEmailLinks
{
    private static readonly ActivitySource Source = new(Telemetry.UserEmailLinksSource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly IDomainPostman _domainPostman;
    private readonly ILogger<CleanupExpiredEmailLinks> _logger;

    public CleanupExpiredEmailLinks(
        ITableClientFactory tableClientFactory,
        IDomainPostman domainPostman,
        ILogger<CleanupExpiredEmailLinks> logger)
    {
        _tableClientFactory = tableClientFactory;
        _domainPostman = domainPostman;
        _logger = logger;
    }

    [Function(nameof(CleanupExpiredEmailLinks))]
    public async Task Run(
        [QueueTrigger(RunEmailLinkCleanup.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        RunEmailLinkCleanup message, FunctionContext functionContext, CancellationToken token)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(EmailLinkTelemetry.CleanupSpan);
        await ExpiredEmailLinks.RemoveAndReport(_tableClientFactory.TableStorageExpiredEmailLinksRemover(),
                _domainPostman.SendMessages, DateTimeOffset.UtcNow, token)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(deleted => logger => logger.LogInformation(
                "(Manual) Email link cleanup deleted {email_link.deleted_count} expired links", deleted))
            .Complete(_logger);
    }

    [Function("ScheduledEmailLinkCleanup")]
    public async Task RunScheduled([TimerTrigger("%EmailLinkCleanupSchedule%")] TimerInfo timer,
        CancellationToken token)
    {
        using var activity = Source.StartActivity(EmailLinkTelemetry.CleanupSpan);
        await ExpiredEmailLinks.Remove(_tableClientFactory.TableStorageExpiredEmailLinksRemover(),
                DateTimeOffset.UtcNow, token)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(deleted => logger => logger.LogInformation(
                "(Scheduled) Email link cleanup deleted {email_link.deleted_count} expired links. Next run: {schedule.next_run}",
                deleted, timer.ScheduleStatus?.Next))
            .Complete(_logger);
    }
}
