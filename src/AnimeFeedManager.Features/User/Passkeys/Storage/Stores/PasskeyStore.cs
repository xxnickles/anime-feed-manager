namespace AnimeFeedManager.Features.User.Passkeys.Storage.Stores;

public closed record PasskeyLookup;

public sealed record FoundPasskey(StoredPasskey Passkey) : PasskeyLookup;

public sealed record NoPasskey : PasskeyLookup;

public closed record PasskeyOwnerLookup;

public sealed record FoundPasskeyOwner(NoEmptyString UserId) : PasskeyOwnerLookup;

public sealed record NoPasskeyOwner : PasskeyOwnerLookup;

public delegate Task<Result<ImmutableArray<StoredPasskey>, StorageError>> UserPasskeysGetter(NoEmptyString userId,
    CancellationToken cancellationToken = default);

public delegate Task<Result<PasskeyLookup, StorageError>> UserPasskeyGetter(NoEmptyString userId, CredentialId id,
    CancellationToken cancellationToken = default);

public delegate Task<Result<PasskeyOwnerLookup, StorageError>> PasskeyOwnerGetter(CredentialId id,
    CancellationToken cancellationToken = default);

/// <summary>Claims the credential id, then stores the passkey; fails with <see cref="StorageError.AlreadyExists"/> when the id is taken.</summary>
public delegate Task<Result<Unit, StorageError>> PasskeyAdder(NoEmptyString userId, StoredPasskey passkey,
    CancellationToken cancellationToken = default);

/// <summary>Deletes the passkey, then its credential id claim.</summary>
public delegate Task<Result<Unit, StorageError>> PasskeyRemover(NoEmptyString userId, CredentialId id,
    CancellationToken cancellationToken = default);

/// <summary>Fails with <see cref="StorageError.NotFound"/> when <paramref name="userId"/> has no such passkey.</summary>
public delegate Task<Result<Unit, StorageError>> PasskeyRenamer(NoEmptyString userId, CredentialId id,
    NoEmptyString name, CancellationToken cancellationToken = default);

/// <summary>Writes back what a verified sign-in changed; fails with <see cref="StorageError.NotFound"/> when the passkey is gone.</summary>
public delegate Task<Result<Unit, StorageError>> PasskeyUseRecorder(NoEmptyString userId, CredentialId id,
    uint signCount, bool isBackedUp, DateTimeOffset usedAt, CancellationToken cancellationToken = default);

public static class PasskeyStore
{
    extension(ITableClientFactory clientFactory)
    {
        public UserPasskeysGetter TableStorageUserPasskeysGetter() =>
            (userId, cancellationToken) =>
            {
                string partition = userId;
                return clientFactory.GetClient<PasskeyStorage>()
                    .WithOperationName(nameof(TableStorageUserPasskeysGetter))
                    .WithLogProperty(Telemetry.UserIdTag, partition)
                    .Bind(client => client.ExecuteQuery<PasskeyStorage>(
                        row => row.PartitionKey == partition
                               && row.RowKey!.CompareTo(PasskeyKeys.RowPrefix) >= 0
                               && row.RowKey!.CompareTo(PasskeyKeys.RowPrefixEnd) < 0,
                        cancellationToken))
                    .Bind(rows => rows.Select(ParseAsPasskey).CollectAll(
                        ImmutableArray<StoredPasskey> (passkeys) => [.. passkeys],
                        StorageError (errors) => new StorageError.BatchFailed("Stored passkeys are unreadable", [.. errors])));
            };

        public UserPasskeyGetter TableStorageUserPasskeyGetter() =>
            (userId, id, cancellationToken) =>
            {
                string partition = userId;
                var row = PasskeyKeys.Row(id);
                return clientFactory.GetClient<PasskeyStorage>()
                    .WithOperationName(nameof(TableStorageUserPasskeyGetter))
                    .WithLogProperty(Telemetry.UserIdTag, partition)
                    .Bind(client => client.ExecuteQuery<PasskeyStorage>(
                        r => r.PartitionKey == partition && r.RowKey == row,
                        cancellationToken))
                    .Bind(rows => rows.IsEmpty
                        ? Result<PasskeyLookup, StorageError>.Success(new NoPasskey())
                        : ParseAsPasskey(rows[0]).Map(PasskeyLookup (passkey) => new FoundPasskey(passkey)));
            };

        public PasskeyOwnerGetter TableStoragePasskeyOwnerGetter() =>
            (id, cancellationToken) =>
            {
                var partition = PasskeyKeys.IndexPartition(id);
                return clientFactory.GetClient<PasskeyIndexStorage>()
                    .WithOperationName(nameof(TableStoragePasskeyOwnerGetter))
                    .Bind(client => client.ExecuteQuery<PasskeyIndexStorage>(
                        r => r.PartitionKey == partition && r.RowKey == PasskeyKeys.IndexRow,
                        cancellationToken))
                    .Bind(ParseAsOwner);
            };

        public PasskeyAdder TableStoragePasskeyAdder() =>
            (userId, passkey, cancellationToken) => clientFactory.GetClient<PasskeyStorage>()
                .WithOperationName(nameof(TableStoragePasskeyAdder))
                .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
                .Bind(client => client.TryExecute<PasskeyIndexStorage>(c => c.AddEntityAsync(new PasskeyIndexStorage
                        {
                            PartitionKey = PasskeyKeys.IndexPartition(passkey.Id),
                            RowKey = PasskeyKeys.IndexRow,
                            UserId = userId
                        }, cancellationToken))
                    .Bind(_ => client.TryExecute<PasskeyStorage>(c =>
                        c.AddEntityAsync(ToStorage(userId, passkey), cancellationToken))))
                .WithDefaultMap();

        public PasskeyRemover TableStoragePasskeyRemover() =>
            (userId, id, cancellationToken) => clientFactory.GetClient<PasskeyStorage>()
                .WithOperationName(nameof(TableStoragePasskeyRemover))
                .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
                .Bind(client => client.TryExecute<PasskeyStorage>(c =>
                        c.DeleteEntityAsync(userId, PasskeyKeys.Row(id), ETag.All, cancellationToken))
                    .Bind(_ => client.TryExecute<PasskeyIndexStorage>(c =>
                        c.DeleteEntityAsync(PasskeyKeys.IndexPartition(id), PasskeyKeys.IndexRow, ETag.All,
                            cancellationToken))))
                .WithDefaultMap();

        public PasskeyRenamer TableStoragePasskeyRenamer() =>
            (userId, id, name, cancellationToken) => clientFactory.GetClient<PasskeyStorage>()
                .WithOperationName(nameof(TableStoragePasskeyRenamer))
                .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
                .Bind(client => client.TryExecute<PasskeyStorage>(c => c.UpdateEntityAsync(
                    new TableEntity(userId, PasskeyKeys.Row(id))
                    {
                        [nameof(PasskeyStorage.Name)] = name.ToString()
                    }, ETag.All, TableUpdateMode.Merge, cancellationToken)))
                .WithDefaultMap();

        public PasskeyUseRecorder TableStoragePasskeyUseRecorder() =>
            (userId, id, signCount, isBackedUp, usedAt, cancellationToken) => clientFactory.GetClient<PasskeyStorage>()
                .WithOperationName(nameof(TableStoragePasskeyUseRecorder))
                .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
                .Bind(client => client.TryExecute<PasskeyStorage>(c => c.UpdateEntityAsync(
                    new TableEntity(userId, PasskeyKeys.Row(id))
                    {
                        [nameof(PasskeyStorage.SignCount)] = (long)signCount,
                        [nameof(PasskeyStorage.IsBackedUp)] = isBackedUp,
                        [nameof(PasskeyStorage.LastUsedAt)] = usedAt
                    }, ETag.All, TableUpdateMode.Merge, cancellationToken)))
                .WithDefaultMap();
    }

    private static PasskeyStorage ToStorage(NoEmptyString userId, StoredPasskey passkey) => new()
    {
        PartitionKey = userId,
        RowKey = PasskeyKeys.Row(passkey.Id),
        CredentialId = passkey.Id.Bytes,
        PublicKey = passkey.PublicKey,
        SignCount = passkey.SignCount,
        Transports = string.Join(',', passkey.Transports),
        IsUserVerified = passkey.IsUserVerified,
        IsBackupEligible = passkey.IsBackupEligible,
        IsBackedUp = passkey.IsBackedUp,
        Aaguid = passkey.Aaguid,
        AttestationObject = passkey.AttestationObject,
        ClientDataJson = passkey.ClientDataJson,
        Name = passkey.Name,
        CreatedAt = passkey.CreatedAt,
        LastUsedAt = passkey.LastUsedAt
    };

    private static Result<StoredPasskey, StorageError> ParseAsPasskey(PasskeyStorage row) =>
        NonEmptyBytes(row.CredentialId, nameof(PasskeyStorage.CredentialId))
            .And(NonEmptyBytes(row.PublicKey, nameof(PasskeyStorage.PublicKey)))
            .And(AsSignCount(row.SignCount))
            .Map(data => new StoredPasskey(
                CredentialId.FromBytes(data.Item1),
                data.Item2,
                data.Item3,
                [.. row.Transports.Split(',', StringSplitOptions.RemoveEmptyEntries)],
                row.IsUserVerified,
                row.IsBackupEligible,
                row.IsBackedUp,
                row.Aaguid,
                row.AttestationObject,
                row.ClientDataJson,
                row.Name,
                row.CreatedAt,
                row.LastUsedAt))
            .AsResult()
            .MapError(StorageError (fields) => new StorageError.InvalidRecord(typeof(PasskeyStorage), fields.Errors));

    private static Result<PasskeyOwnerLookup, StorageError> ParseAsOwner(ImmutableArray<PasskeyIndexStorage> rows)
    {
        if (rows.IsEmpty)
            return new NoPasskeyOwner();

        return rows[0].UserId.ParseAsNonEmpty()
            .Map(PasskeyOwnerLookup (userId) => new FoundPasskeyOwner(userId))
            .AsResult()
            .MapError(StorageError (fields) => new StorageError.InvalidRecord(typeof(PasskeyIndexStorage), fields.Errors));
    }

    private static Validation<byte[]> NonEmptyBytes(byte[] value, string field) => value.Length > 0
        ? Validation<byte[]>.Valid(value)
        : Validation<byte[]>.Invalid(new FieldError(field, ["Is empty"]));

    private static Validation<uint> AsSignCount(long value) => value is >= 0 and <= uint.MaxValue
        ? Validation<uint>.Valid((uint)value)
        : Validation<uint>.Invalid(new FieldError(nameof(PasskeyStorage.SignCount), ["Out of range"]));
}
