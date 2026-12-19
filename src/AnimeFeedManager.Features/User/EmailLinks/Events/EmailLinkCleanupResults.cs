namespace AnimeFeedManager.Features.User.EmailLinks.Events;

public sealed record EmailLinkCleanupCompleted(int DeletedCount) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, UserJsonContext.Default.EmailLinkCleanupCompleted);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Email link cleanup completed",
            builder =>
            {
                builder.AddContent(1, DeletedCount switch
                {
                    0 => "No expired links to delete.",
                    1 => "1 expired link deleted.",
                    _ => $"{DeletedCount} expired links deleted."
                });
            });
    }
}

public sealed record EmailLinkCleanupFailed : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, UserJsonContext.Default.EmailLinkCleanupFailed);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Email link cleanup failed",
            builder => { builder.AddContent(1, "Check the logs, then run the cleanup again."); });
    }
}
