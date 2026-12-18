using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

namespace AnimeFeedManager.Features.User.EmailLinks;

public static class ExpiredEmailLinks
{
    /// <summary>Deletes links of every purpose that expired before <paramref name="now"/>; returns how many.</summary>
    public static Task<Result<int, StorageError>> Remove(
        ExpiredEmailLinksRemover remover,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        remover(now, cancellationToken);
}
