namespace AnimeFeedManager.Features.User.Accounts.Events;

public sealed record AccountPurged(string UserId) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, UserJsonContext.Default.AccountPurged);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Account deleted",
            builder => { builder.AddContent(1, $"Account {UserId} and its data were deleted; the notice was emailed."); });
    }
}

public sealed record AccountPurgeFailed(string UserId) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, UserJsonContext.Default.AccountPurgeFailed);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Account deletion failed",
            builder => { builder.AddContent(1, $"Data of account {UserId} may be left behind. Check the logs."); });
    }
}

public sealed record AdminRoleGrantNotified(string UserId) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, UserJsonContext.Default.AdminRoleGrantNotified);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Admin access granted",
            builder => { builder.AddContent(1, $"Account {UserId} is now an admin; the notice was emailed."); });
    }
}

public sealed record AdminRoleGrantNoticeFailed(string UserId) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, UserJsonContext.Default.AdminRoleGrantNoticeFailed);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Admin access notice failed",
            builder => { builder.AddContent(1, $"Account {UserId} is an admin, but the notice email wasn't sent. Check the logs."); });
    }
}
