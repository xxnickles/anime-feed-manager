namespace AnimeFeedManager.Features.User.Accounts;

public closed record AccountError(string Message) : DomainError(Message)
{
    public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);

    public sealed record AccountNotFound() : AccountError("The account doesn't exist");

    public sealed record AdminNotRemovable() : AccountError("An admin account can't be removed");

    public sealed record OwnRoleUnchangeable() : AccountError("Admins can't change their own role");
}
