namespace AnimeFeedManager.Features.User.Authentication.Storage.Stores;

public delegate Task<Result<Unit, StorageError>> UserUpdater(Email email, string userId, UserRole role,
    CancellationToken cancellationToken = default);

/// <summary>Claims <paramref name="email"/> for <paramref name="userId"/>; fails with <see cref="StorageError.AlreadyExists"/> when taken.</summary>
public delegate Task<Result<Unit, StorageError>> UserEmailIndexAdder(Email email, string userId,
    CancellationToken cancellationToken = default);

/// <summary>Points <paramref name="email"/> at <paramref name="userId"/> whatever it pointed at before.</summary>
public delegate Task<Result<Unit, StorageError>> UserEmailIndexReplacer(Email email, string userId,
    CancellationToken cancellationToken = default);

public static class UserStore
{
    public static UserUpdater TableStorageUserUpdater(this ITableClientFactory clientFactory) =>
        (email, userId, role, cancellationToken) =>
            clientFactory.GetClient<UserStorage>()
                .Bind(client => client.UpsertUser(email, userId, role, cancellationToken));

    public static UserEmailIndexAdder TableStorageUserEmailIndexAdder(this ITableClientFactory clientFactory) =>
        (email, userId, cancellationToken) =>
            clientFactory.GetClient<UserEmailIndexStorage>()
                .Bind(client => client.TryExecute<UserEmailIndexStorage>(c => c.AddEntityAsync(new UserEmailIndexStorage
                    {
                        PartitionKey = UserKeys.EmailPartition(email),
                        RowKey = UserKeys.EmailIndexRow,
                        UserId = userId
                    }, cancellationToken)))
                .WithOperationName(nameof(TableStorageUserEmailIndexAdder))
                .WithLogProperty(Telemetry.UserIdTag, userId)
                .WithDefaultMap();

    public static UserEmailIndexReplacer TableStorageUserEmailIndexReplacer(this ITableClientFactory clientFactory) =>
        (email, userId, cancellationToken) =>
            clientFactory.GetClient<UserEmailIndexStorage>()
                .Bind(client => client.TryExecute<UserEmailIndexStorage>(c => c.UpsertEntityAsync(new UserEmailIndexStorage
                    {
                        PartitionKey = UserKeys.EmailPartition(email),
                        RowKey = UserKeys.EmailIndexRow,
                        UserId = userId
                    }, TableUpdateMode.Replace, cancellationToken)))
                .WithOperationName(nameof(TableStorageUserEmailIndexReplacer))
                .WithLogProperty(Telemetry.UserIdTag, userId)
                .WithDefaultMap();

    private static Task<Result<Unit, StorageError>> UpsertUser(
        this TableClient tableClient,
        Email email,
        string userId,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        return tableClient.TryExecute<UserStorage>(client => client.UpsertEntityAsync(new UserStorage
            {
                PartitionKey = userId,
                RowKey = UserKeys.UserRow,
                Email = email,
                Role = role.ToString()
            }, cancellationToken: cancellationToken))
            .WithOperationName(nameof(UpsertUser))
            .WithLogProperties([
                new KeyValuePair<string, object>(Telemetry.UserIdTag, userId),
                // Comma-joined in logs; a role array would stringify as its type name
                new KeyValuePair<string, object>(Telemetry.UserRolesTag, role.ToString())
            ])
            .WithDefaultMap();
    }
}