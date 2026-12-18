namespace AnimeFeedManager.Features.User.EmailLinks;

public static class EmailLinkTelemetry
{
    public const string SendRecoveryLinkSpan = "User.EmailLinks.SendRecoveryLink";
    public const string SendRegistrationLinkSpan = "User.EmailLinks.SendRegistrationLink";
    public const string CleanupSpan = "User.EmailLinks.Cleanup";
}
