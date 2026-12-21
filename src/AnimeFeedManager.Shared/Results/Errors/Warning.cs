namespace AnimeFeedManager.Shared.Results.Errors;

public sealed record Warning(string Message) : DomainError(Message)
{
    public override Action<ILogger> LogAction() => logger => logger.LogWarning("{domain_error.message}", Message);
}
