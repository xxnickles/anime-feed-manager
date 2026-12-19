namespace AnimeFeedManager.Features.User.Authentication.Storage.Stores;

public closed record StoredUser;

public record ValidStoredUser(Email Email, NoEmptyString UserId, UserRole Role) : StoredUser;

public record NotAStoredUser : StoredUser;

public delegate Task<Result<StoredUser, StorageError>>
    ExistentUserGetterByEmail(Email email, CancellationToken cancellationToken = default);

public delegate Task<Result<StoredUser, StorageError>> ExistentUserGetterById(NoEmptyString id,
    CancellationToken cancellationToken = default);

public static class ExistentUser
{
    extension(ITableClientFactory clientFactory)
    {
        public ExistentUserGetterByEmail TableStorageExistentUserGetterByEmail() =>
            (email, cancellationToken) =>
            {
                var partition = UserKeys.EmailPartition(email);
                return clientFactory.GetClient<UserEmailIndexStorage>()
                    .WithOperationName(nameof(TableStorageExistentUserGetterByEmail))
                    .Bind(client =>
                        client.ExecuteQuery<UserEmailIndexStorage>(
                            index => index.PartitionKey == partition && index.RowKey == UserKeys.EmailIndexRow,
                            cancellationToken))
                    .Bind(indexes => indexes.IsEmpty
                        ? Task.FromResult(Result<StoredUser, StorageError>.Success(new NotAStoredUser()))
                        : ByIndexedId(clientFactory, indexes[0], cancellationToken));
            };

        public ExistentUserGetterById TableStorageExistentUserGetterById() =>
            (id, cancellationToken) => GetById(clientFactory, id, cancellationToken);
    }

    private static Task<Result<StoredUser, StorageError>> GetById(ITableClientFactory clientFactory, NoEmptyString id,
        CancellationToken cancellationToken)
    {
        string partition = id;
        return clientFactory.GetClient<UserStorage>()
            .WithOperationName(nameof(GetById))
            .WithLogProperty(Telemetry.UserIdTag, partition)
            .Bind(client =>
                client.ExecuteQuery<UserStorage>(
                    storage => storage.PartitionKey == partition && storage.RowKey == UserKeys.UserRow,
                    cancellationToken))
            .Bind(ParseAsUser);
    }

    // An index whose user row is missing reads as no user.
    private static Task<Result<StoredUser, StorageError>> ByIndexedId(ITableClientFactory clientFactory,
        UserEmailIndexStorage index, CancellationToken cancellationToken) =>
        index.UserId.ParseAsNonEmpty()
            .AsResult()
            .MapError(StorageError (fields) =>
                new StorageError.InvalidRecord(typeof(UserEmailIndexStorage), fields.Errors))
            .Bind(userId => GetById(clientFactory, userId, cancellationToken));

    private static Result<StoredUser, StorageError> ParseAsUser(ImmutableArray<UserStorage> storage)
    {
        // No match
        if (storage.Length == 0)
            return new NotAStoredUser();

        // we can guarantee at least a match
        var matchingStorage = storage[0];

        return matchingStorage.Email.ParseAsEmail()
            .And((matchingStorage.PartitionKey ?? string.Empty).ParseAsNonEmpty())
            .Map(StoredUser (data) => new ValidStoredUser(data.Item1, data.Item2, UserRole.FromString(matchingStorage.Role)))
            .AsResult()
            .MapError(StorageError (fields) => new StorageError.InvalidRecord(typeof(UserStorage), fields.Errors));
    }
}