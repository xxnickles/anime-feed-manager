using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Web.Features.Admin.AccountCards;

namespace AnimeFeedManager.Web.Features.Admin.Endpoints;

internal static class AccountAdminHandlers
{
    private static readonly ActivitySource Source = new(Telemetry.WebAdminSource);

    internal static async Task<RazorComponentResult> TriggerEmailLinkCleanup(
        [FromForm] Noop noop,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<EmailLinkCleanupTrigger> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.TriggerEmailLinkCleanupSpan);
        return await domainPostman.SendMessages([new RunEmailLinkCleanup()], cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentNotification(new Noop(), error => error.ToContent())
            .For<EmailLinkCleanupTrigger>();
    }
}
