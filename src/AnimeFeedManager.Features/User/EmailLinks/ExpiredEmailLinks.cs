using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

namespace AnimeFeedManager.Features.User.EmailLinks;

[Widens]
public partial union EmailLinkCleanupError(StorageError, DeliveryError);

public static class ExpiredEmailLinks
{
    /// <summary>Deletes links of every purpose that expired before <paramref name="now"/>; returns how many.</summary>
    public static Task<Result<int, StorageError>> Remove(
        ExpiredEmailLinksRemover remover,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        remover(now, cancellationToken);

    /// <summary><see cref="Remove"/>, with the outcome sent to admins as a toast and an event history entry.</summary>
    public static Task<Result<int, EmailLinkCleanupError>> RemoveAndReport(
        ExpiredEmailLinksRemover remover,
        DomainCollectionSender domainPostman,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        Remove(remover, now, cancellationToken)
            .MapError(error => (EmailLinkCleanupError)error)
            .Bind(deleted => domainPostman(
                    [AdminEvent(EventType.Completed, new EmailLinkCleanupCompleted(deleted).AsEventPayload())],
                    cancellationToken)
                .Map(_ => deleted))
            .SendOnError(domainPostman,
                [AdminEvent(EventType.Error, new EmailLinkCleanupFailed().AsEventPayload())], cancellationToken);

    private static SystemEvent AdminEvent(EventType type, EventPayload payload) =>
        new(TargetConsumer.Admin(), EventTarget.Both, type, payload);
}
