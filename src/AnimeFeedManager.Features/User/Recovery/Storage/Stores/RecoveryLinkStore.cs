namespace AnimeFeedManager.Features.User.Recovery.Storage.Stores;

public closed record StoredRecoveryLink;

public sealed record FoundRecoveryLink(NoEmptyString UserId, DateTimeOffset ExpiresAt, ETag ETag) : StoredRecoveryLink;

public sealed record NoRecoveryLink : StoredRecoveryLink;

public delegate Task<Result<Unit, StorageError>> RecoveryLinkSaver(RecoveryTokenHash hash, NoEmptyString userId,
    DateTimeOffset expiresAt, CancellationToken cancellationToken = default);

public delegate Task<Result<StoredRecoveryLink, StorageError>> RecoveryLinkGetter(RecoveryTokenHash hash,
    CancellationToken cancellationToken = default);

/// <summary>Deletes the link only if it still matches <paramref name="etag"/>; a lost race fails with Conflict or NotFound.</summary>
public delegate Task<Result<Unit, StorageError>> RecoveryLinkConsumer(RecoveryTokenHash hash, ETag etag,
    CancellationToken cancellationToken = default);

/// <summary>Deletes links that expired before <paramref name="now"/>; returns how many.</summary>
public delegate Task<Result<int, StorageError>> ExpiredRecoveryLinksRemover(DateTimeOffset now,
    CancellationToken cancellationToken = default);

public static class RecoveryLinkStore
{
    extension(ITableClientFactory clientFactory)
    {
        public RecoveryLinkSaver TableStorageRecoveryLinkSaver() =>
            (hash, userId, expiresAt, cancellationToken) => clientFactory.GetClient<RecoveryLinkStorage>()
                .WithOperationName(nameof(TableStorageRecoveryLinkSaver))
                .WithLogProperty(Telemetry.UserIdTag, userId)
                .Bind(client => client.TryExecute<RecoveryLinkStorage>(c => c.AddEntityAsync(new RecoveryLinkStorage
                    {
                        RowKey = hash,
                        UserId = userId,
                        ExpiresAt = expiresAt
                    }, cancellationToken)))
                .WithDefaultMap();

        public RecoveryLinkGetter TableStorageRecoveryLinkGetter() =>
            (hash, cancellationToken) => clientFactory.GetClient<RecoveryLinkStorage>()
                .WithOperationName(nameof(TableStorageRecoveryLinkGetter))
                .Bind(client =>
                {
                    string rowKey = hash;
                    return client.ExecuteQuery<RecoveryLinkStorage>(
                        row => row.PartitionKey == RecoveryLinkStorage.Partition && row.RowKey == rowKey,
                        cancellationToken);
                })
                .Bind(ParseAsLink);

        public RecoveryLinkConsumer TableStorageRecoveryLinkConsumer() =>
            (hash, etag, cancellationToken) => clientFactory.GetClient<RecoveryLinkStorage>()
                .WithOperationName(nameof(TableStorageRecoveryLinkConsumer))
                .Bind(client => client.TryExecute<RecoveryLinkStorage>(c =>
                    c.DeleteEntityAsync(RecoveryLinkStorage.Partition, hash, etag, cancellationToken)))
                .WithDefaultMap();

        // ETag.All: confirmation never deletes an expired link, so there is no race to guard.
        public ExpiredRecoveryLinksRemover TableStorageExpiredRecoveryLinksRemover() =>
            (now, cancellationToken) => clientFactory.GetClient<RecoveryLinkStorage>()
                .WithOperationName(nameof(TableStorageExpiredRecoveryLinksRemover))
                .Bind(client => client.ExecuteQuery<RecoveryLinkStorage>(
                        row => row.PartitionKey == RecoveryLinkStorage.Partition && row.ExpiresAt < now,
                        cancellationToken,
                        [nameof(RecoveryLinkStorage.PartitionKey), nameof(RecoveryLinkStorage.RowKey)])
                    .Bind(rows => client.AddBatch(
                            rows.Select(row => new RecoveryLinkStorage
                                { PartitionKey = row.PartitionKey, RowKey = row.RowKey, ETag = ETag.All }),
                            cancellationToken,
                            TableTransactionActionType.Delete)
                        .Map(_ => rows.Length)));
    }

    private static Result<StoredRecoveryLink, StorageError> ParseAsLink(ImmutableArray<RecoveryLinkStorage> rows)
    {
        if (rows.IsEmpty)
            return new NoRecoveryLink();

        var row = rows[0];
        return row.UserId.ParseAsNonEmpty()
            .Map(StoredRecoveryLink (userId) => new FoundRecoveryLink(userId, row.ExpiresAt, row.ETag))
            .AsResult()
            .MapError(StorageError (fields) => new StorageError.InvalidRecord(typeof(RecoveryLinkStorage), fields.Errors));
    }
}
