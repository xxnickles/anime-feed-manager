namespace AnimeFeedManager.Shared.Results;

/// <summary>An error that resolves to the DomainError it holds: the error itself, or a union's case.</summary>
public interface IDomainErrorSource
{
    DomainError AsDomainError();
}
