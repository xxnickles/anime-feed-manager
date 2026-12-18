namespace AnimeFeedManager.Features.User.Authentication;

public closed record AuthError(string Message) : DomainError(Message)
{
    public override Action<ILogger> LogAction() => logger => logger.LogError("{domain_error.message}", Message);

    public sealed record RequestFailed(Exception Exception) : AuthError(Exception.Message)
    {
        public override Action<ILogger> LogAction() => logger => logger.LogError(Exception, "{domain_error.message}", Message);
    }

    public sealed record UserNotFound() : AuthError("User doesn't exist in the system");

    /// <summary>The passkey handler refused the browser's response; <paramref name="Reason"/> is its explanation.</summary>
    public sealed record PasskeyRejected(string Reason) : AuthError("The passkey couldn't be verified")
    {
        public override Action<ILogger> LogAction() => logger =>
            logger.LogWarning("{domain_error.message} {domain_error.detail}", Message, Reason);
    }

    /// <summary>The ceremony state is missing or expired, so the response can't be checked against its challenge.</summary>
    public sealed record PasskeyCeremonyExpired() : AuthError("The passkey request expired")
    {
        public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);
    }

    public sealed record PasskeyAlreadyRegistered() : AuthError("The passkey is already registered")
    {
        public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);
    }

    public sealed record UserAlreadyExists(Email Email) : AuthError($"Email '{Email}' already exist in the system");

    public sealed record RecoveryLinkInvalid() : AuthError("Recovery link is invalid or has already been used")
    {
        public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);
    }

    public sealed record RecoveryLinkExpired() : AuthError("Recovery link has expired")
    {
        public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);
    }

    public sealed record RecoveryRateLimited() : AuthError("Recovery requests are rate limited")
    {
        public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);
    }
}
