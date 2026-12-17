using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Recovery.Events;
using AnimeFeedManager.Web.Features.Admin.AccountCards;

namespace AnimeFeedManager.Web.Features.Admin.Endpoints;

internal static class AccountAdminHandlers
{
    private static readonly ActivitySource Source = new(Telemetry.WebAdminSource);

    internal static async Task<RazorComponentResult> TriggerRecoveryLinkCleanup(
        [FromForm] Noop noop,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<RecoveryLinkCleanupTrigger> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.TriggerRecoveryLinkCleanupSpan);
        return await domainPostman.SendMessages([new RunRecoveryLinkCleanup()], cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentNotification(new Noop(), error => error.ToContent())
            .For<RecoveryLinkCleanupTrigger>();
    }
}
