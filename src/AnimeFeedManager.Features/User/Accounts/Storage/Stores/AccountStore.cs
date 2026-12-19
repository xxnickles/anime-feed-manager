using AnimeFeedManager.Features.User.Authentication.Storage;
using AnimeFeedManager.Features.User.Passkeys.Storage;

namespace AnimeFeedManager.Features.User.Accounts.Storage.Stores;

/// <summary>Deletes the user row, which makes the account unreachable; succeeds when it is already gone.</summary>
public delegate Task<Result<Unit, StorageError>> UserRowRemover(NoEmptyString userId,
    CancellationToken cancellationToken = default);

/// <summary>Deletes every row in the user's partition plus the credential index rows of its passkeys; returns how many.</summary>
public delegate Task<Result<int, StorageError>> UserPartitionPurger(NoEmptyString userId,
    CancellationToken cancellationToken = default);

/// <summary>Deletes the email index row only while it still points at <paramref name="userId"/>.</summary>
public delegate Task<Result<Unit, StorageError>> UserEmailIndexReleaser(Email email, NoEmptyString userId,
    CancellationToken cancellationToken = default);

public static class AccountStore
{
    extension(ITableClientFactory clientFactory)
    {
        public UserRowRemover TableStorageUserRowRemover() =>
            (userId, cancellationToken) => clientFactory.GetClient<UserStorage>()
                .WithOperationName(nameof(TableStorageUserRowRemover))
                .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
                .Bind(client => client.TryExecute<UserStorage>(c =>
                        c.DeleteEntityAsync(userId, UserKeys.UserRow, ETag.All, cancellationToken))
                    .WithDefaultMap())
                .AsGone();

        public UserPartitionPurger TableStorageUserPartitionPurger() =>
            (userId, cancellationToken) =>
            {
                string partition = userId;
                return clientFactory.GetClient<UserStorage>()
                    .WithOperationName(nameof(TableStorageUserPartitionPurger))
                    .WithLogProperty(Telemetry.UserIdTag, partition)
                    .Bind(client => client.ExecuteQuery<TableEntity>(
                            TableClient.CreateQueryFilter($"PartitionKey eq {partition}"),
                            cancellationToken,
                            [nameof(ITableEntity.PartitionKey), nameof(ITableEntity.RowKey)])
                        .Bind(rows =>
                        {
                            // Partition rows first: a batch deleting an already missing index row fails, and a
                            // retry only derives index rows from passkey rows that still exist.
                            var deletes = rows.Concat(CredentialIndexRows(rows)).ToArray();
                            return client.AddBatch(
                                    deletes.Select(row => new TableEntity(row.PartitionKey, row.RowKey) { ETag = ETag.All }),
                                    cancellationToken,
                                    TableTransactionActionType.Delete)
                                .Map(_ => deletes.Length);
                        }));
            };

        public UserEmailIndexReleaser TableStorageUserEmailIndexReleaser() =>
            (email, userId, cancellationToken) =>
            {
                var partition = UserKeys.EmailPartition(email);
                string owner = userId;
                return clientFactory.GetClient<UserEmailIndexStorage>()
                    .WithOperationName(nameof(TableStorageUserEmailIndexReleaser))
                    .WithLogProperty(Telemetry.UserIdTag, owner)
                    .Bind(client => client.ExecuteQuery<UserEmailIndexStorage>(
                            index => index.PartitionKey == partition && index.RowKey == UserKeys.EmailIndexRow,
                            cancellationToken)
                        .Bind(indexes => indexes.FirstOrDefault(index => index.UserId == owner) switch
                        {
                            { } owned => client.TryExecute<UserEmailIndexStorage>(c =>
                                    c.DeleteEntityAsync(partition, UserKeys.EmailIndexRow, owned.ETag, cancellationToken))
                                .WithDefaultMap()
                                // Conflict: re-registration took the claim over since it was read.
                                .BindOnErrorWhen(_ => Result<Unit, StorageError>.Success(new Unit()),
                                    error => error is StorageError.Conflict or StorageError.NotFound),
                            null => Task.FromResult(Result<Unit, StorageError>.Success(new Unit()))
                        }));
            };
    }

    // A passkey's row key doubles as its credential index partition.
    private static IEnumerable<TableEntity> CredentialIndexRows(IEnumerable<TableEntity> partitionRows) =>
        partitionRows
            .Where(row => row.RowKey.StartsWith(PasskeyKeys.RowPrefix, StringComparison.Ordinal))
            .Select(row => new TableEntity(row.RowKey, PasskeyKeys.IndexRow));

    private static Task<Result<Unit, StorageError>> AsGone(this Task<Result<Unit, StorageError>> delete) =>
        delete.BindOnErrorWhen(_ => Result<Unit, StorageError>.Success(new Unit()),
            error => error is StorageError.NotFound);
}
