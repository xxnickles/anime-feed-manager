using AnimeFeedManager.Features.User.Passkeys;

namespace AnimeFeedManager.Features.Tests.Helpers;

internal static class TestPasskeys
{
    internal static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    internal static CredentialId Id(byte value) => CredentialId.FromBytes([value]);

    internal static StoredPasskey Passkey(byte id) => new(
        Id(id), [10, id], 0, ["internal"], true, true, true, new byte[16], [], [],
        $"Passkey {id}", CreatedAt, null);
}

/// <summary>Passkey storage delegates over a list; ids in <c>failingDeletes</c> fail to delete.</summary>
internal sealed class InMemoryPasskeys(IEnumerable<StoredPasskey> passkeys, params CredentialId[] failingDeletes)
{
    private readonly List<StoredPasskey> _passkeys = [.. passkeys];

    internal ImmutableArray<StoredPasskey> Stored => [.. _passkeys];

    internal int Deletes { get; private set; }

    internal Task<Result<ImmutableArray<StoredPasskey>, StorageError>> GetAll(NoEmptyString userId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result<ImmutableArray<StoredPasskey>, StorageError>.Success([.. _passkeys]));

    internal Task<Result<Unit, StorageError>> Add(NoEmptyString userId, StoredPasskey passkey,
        CancellationToken cancellationToken)
    {
        if (_passkeys.Any(p => p.Id.Equals(passkey.Id)))
            return Task.FromResult(Result<Unit, StorageError>.Failure(new StorageError.AlreadyExists(typeof(object))));

        _passkeys.Add(passkey);
        return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
    }

    internal Task<Result<Unit, StorageError>> Remove(NoEmptyString userId, CredentialId id,
        CancellationToken cancellationToken)
    {
        Deletes++;
        if (failingDeletes.Contains(id))
            return Task.FromResult(Result<Unit, StorageError>.Failure(
                new StorageError.RequestFailed("delete", new Exception("boom"))));

        _passkeys.RemoveAll(p => p.Id.Equals(id));
        return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
    }

    internal Task<Result<Unit, StorageError>> Rename(NoEmptyString userId, CredentialId id, NoEmptyString name,
        CancellationToken cancellationToken)
    {
        var index = _passkeys.FindIndex(p => p.Id.Equals(id));
        if (index < 0)
            return Task.FromResult(Result<Unit, StorageError>.Failure(new StorageError.NotFound(typeof(object))));

        _passkeys[index] = _passkeys[index] with { Name = name };
        return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
    }
}
