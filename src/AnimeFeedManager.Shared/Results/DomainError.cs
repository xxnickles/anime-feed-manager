namespace AnimeFeedManager.Shared.Results;

public abstract record DomainError(string Message) : IDomainErrorSource
{
    public override string ToString() => Message;

    public abstract Action<ILogger> LogAction();

    DomainError IDomainErrorSource.AsDomainError() => this;
}
