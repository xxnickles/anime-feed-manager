using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Features.User.EmailLinks.Storage;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

namespace AnimeFeedManager.Features.User.Recovery.Storage.Stores;

public closed record StoredRecoveryLink;

public sealed record FoundRecoveryLink(NoEmptyString UserId, DateTimeOffset ExpiresAt, ETag ETag) : StoredRecoveryLink;

public sealed record NoRecoveryLink : StoredRecoveryLink;

public delegate Task<Result<Unit, StorageError>> RecoveryLinkSaver(EmailLinkTokenHash hash, NoEmptyString userId,
    DateTimeOffset expiresAt, CancellationToken cancellationToken = default);

public delegate Task<Result<StoredRecoveryLink, StorageError>> RecoveryLinkGetter(EmailLinkTokenHash hash,
    CancellationToken cancellationToken = default);

public static class RecoveryLinkStore
{
    extension(ITableClientFactory clientFactory)
    {
        public RecoveryLinkSaver TableStorageRecoveryLinkSaver() =>
            (hash, userId, expiresAt, cancellationToken) => clientFactory.GetClient<EmailLinkStorage>()
                .WithOperationName(nameof(TableStorageRecoveryLinkSaver))
                .WithLogProperty(Telemetry.UserIdTag, userId)
                .Bind(client => client.TryExecute<EmailLinkStorage>(c => c.AddEntityAsync(new EmailLinkStorage
                    {
                        RowKey = hash,
                        Purpose = EmailLinkPurpose.Recovery,
                        UserId = userId,
                        ExpiresAt = expiresAt
                    }, cancellationToken)))
                .WithDefaultMap();

        public RecoveryLinkGetter TableStorageRecoveryLinkGetter() =>
            (hash, cancellationToken) => clientFactory.GetClient<EmailLinkStorage>()
                .WithOperationName(nameof(TableStorageRecoveryLinkGetter))
                .Bind(client => client.QueryLink(EmailLinkPurpose.Recovery, hash, cancellationToken))
                .Bind(ParseAsLink);
    }

    private static Result<StoredRecoveryLink, StorageError> ParseAsLink(ImmutableArray<EmailLinkStorage> rows)
    {
        if (rows.IsEmpty)
            return new NoRecoveryLink();

        var row = rows[0];
        return row.UserId.ParseAsNonEmpty()
            .Map(StoredRecoveryLink (userId) => new FoundRecoveryLink(userId, row.ExpiresAt, row.ETag))
            .AsResult()
            .MapError(StorageError (fields) => new StorageError.InvalidRecord(typeof(EmailLinkStorage), fields.Errors));
    }
}
