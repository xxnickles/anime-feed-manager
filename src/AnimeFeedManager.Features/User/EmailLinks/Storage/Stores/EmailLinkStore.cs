namespace AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

/// <summary>Deletes the link only if it still matches <paramref name="etag"/>; a lost race fails with Conflict or NotFound.</summary>
public delegate Task<Result<Unit, StorageError>> EmailLinkConsumer(EmailLinkTokenHash hash, ETag etag,
    CancellationToken cancellationToken = default);

/// <summary>Deletes links of every purpose that expired before <paramref name="now"/>; returns how many.</summary>
public delegate Task<Result<int, StorageError>> ExpiredEmailLinksRemover(DateTimeOffset now,
    CancellationToken cancellationToken = default);

public static class EmailLinkStore
{
    extension(ITableClientFactory clientFactory)
    {
        public EmailLinkConsumer TableStorageEmailLinkConsumer() =>
            (hash, etag, cancellationToken) => clientFactory.GetClient<EmailLinkStorage>()
                .WithOperationName(nameof(TableStorageEmailLinkConsumer))
                .Bind(client => client.TryExecute<EmailLinkStorage>(c =>
                    c.DeleteEntityAsync(EmailLinkStorage.Partition, hash, etag, cancellationToken)))
                .WithDefaultMap();

        // ETag.All: confirmation never deletes an expired link, so there is no race to guard.
        public ExpiredEmailLinksRemover TableStorageExpiredEmailLinksRemover() =>
            (now, cancellationToken) => clientFactory.GetClient<EmailLinkStorage>()
                .WithOperationName(nameof(TableStorageExpiredEmailLinksRemover))
                .Bind(client => client.ExecuteQuery<EmailLinkStorage>(
                        row => row.PartitionKey == EmailLinkStorage.Partition && row.ExpiresAt < now,
                        cancellationToken,
                        [nameof(EmailLinkStorage.PartitionKey), nameof(EmailLinkStorage.RowKey)])
                    .Bind(rows => client.AddBatch(
                            rows.Select(row => new EmailLinkStorage
                                { PartitionKey = row.PartitionKey, RowKey = row.RowKey, ETag = ETag.All }),
                            cancellationToken,
                            TableTransactionActionType.Delete)
                        .Map(_ => rows.Length)));
    }

    /// <summary>The link behind <paramref name="hash"/>, only if <paramref name="purpose"/> issued it.</summary>
    internal static Task<Result<ImmutableArray<EmailLinkStorage>, StorageError>> QueryLink(this TableClient client,
        string purpose, EmailLinkTokenHash hash, CancellationToken cancellationToken)
    {
        string rowKey = hash;
        return client.ExecuteQuery<EmailLinkStorage>(
            row => row.PartitionKey == EmailLinkStorage.Partition && row.RowKey == rowKey && row.Purpose == purpose,
            cancellationToken);
    }
}
