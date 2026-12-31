namespace AnimeFeedManager.Features.User.Accounts;

internal static class AccountNotices
{
    internal static SystemEvent AdminEvent(EventTarget target, EventType type, SystemNotificationPayload payload) =>
        new(TargetConsumer.Admin(), target, type, payload.AsEventPayload());

    /// <summary>Sends <paramref name="notice"/> and keeps <paramref name="outcome"/>; a failed send is only logged with it.</summary>
    internal static Task<Result<T, TError>> SendKeeping<T, TError>(DomainCollectionSender sender, DomainMessage notice,
        Result<T, TError> outcome, CancellationToken cancellationToken) =>
        sender([notice], cancellationToken)
            .MatchToValue(_ => outcome, sendError => outcome.AddLog(sendError.LogAction()));
}
