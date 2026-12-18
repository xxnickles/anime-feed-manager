using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;

namespace AnimeFeedManager.Features.Tests.User.Accounts;

internal static class AccountFakes
{
    internal static readonly NoEmptyString UserId = NoEmptyString.FromString("user-1");
    internal static readonly Email UserEmail = Email.FromString("someone@example.com");

    internal static ValidStoredUser AUser(UserRole role) => new(UserEmail, UserId, role);

    internal static ExistentUserGetterById UserById(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    internal static ExistentUserGetterByEmail UserByEmail(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    internal static Task<Result<Unit, StorageError>> Done() =>
        Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));

    internal static Task<Result<T, StorageError>> Failed<T>() =>
        Task.FromResult(Result<T, StorageError>.Failure(new StorageError.RequestFailed("test", new Exception("boom"))));
}

/// <summary>Records every storage or queue call in order, by name.</summary>
internal sealed class CallLog
{
    private readonly List<string> _calls = [];

    internal IReadOnlyList<string> Calls => _calls;

    internal ImmutableArray<DomainMessage> Sent { get; private set; } = [];

    internal void Record(string call) => _calls.Add(call);

    internal DomainCollectionSender Sender(bool delivers = true) => (messages, _) =>
    {
        _calls.Add("send");
        if (!delivers)
            return Task.FromResult(Result<Unit, DeliveryError>.Failure(new DeliveryError.NoTargetBox(typeof(object))));

        Sent = [.. messages];
        return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
    };
}
