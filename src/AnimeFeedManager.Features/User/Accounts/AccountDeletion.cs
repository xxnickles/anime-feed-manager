using AnimeFeedManager.Features.SystemEvents.Storage.Stores;
using AnimeFeedManager.Features.Tv.Subscriptions.Storage.Stores;
using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Accounts.Storage.Stores;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;

namespace AnimeFeedManager.Features.User.Accounts;

[Widens]
public partial union AccountDeletionError(AccountError, StorageError, DeliveryError);

[Widens]
public partial union AccountPurgeError(ValidationError, StorageError);

public sealed record PurgedAccount(NoEmptyString UserId, Email Email);

public static class AccountDeletion
{
    /// <summary>
    /// Queues the purge, then deletes the user row so the account is unreachable at once; refuses admins.
    /// A failed row delete is still removed by the queued purge.
    /// </summary>
    public static Task<Result<ValidStoredUser, AccountDeletionError>> Delete(
        NoEmptyString userId,
        ExistentUserGetterById userGetter,
        DomainCollectionSender sender,
        UserRowRemover remover,
        CancellationToken cancellationToken) =>
        userGetter(userId, cancellationToken)
            .MapError(error => (AccountDeletionError)error)
            .WithOperationName(nameof(Delete))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Bind(Removable)
            .Bind(user => sender([new AccountDeleted(user.UserId, user.Email)], cancellationToken).Map(_ => user))
            .Bind(user => remover(user.UserId, cancellationToken).Map(_ => user));

    /// <summary>Deletes every row the account left behind; idempotent, so a failed run is retried whole.</summary>
    public static Task<Result<PurgedAccount, AccountPurgeError>> Purge(
        AccountDeleted message,
        UserPartitionPurger partitionPurger,
        UserEmailIndexReleaser indexReleaser,
        UserSubscriptionsPurger subscriptionsPurger,
        UserEventsPurger eventsPurger,
        CancellationToken cancellationToken) =>
        ParseMessage(message)
            .AsResult()
            .MapError(error => (AccountPurgeError)error)
            .WithOperationName(nameof(Purge))
            .WithLogProperty(Telemetry.UserIdTag, message.UserId)
            .Bind(account => partitionPurger(account.UserId, cancellationToken).Map(_ => account))
            .Bind(account => indexReleaser(account.Email, account.UserId, cancellationToken).Map(_ => account))
            .Bind(account => subscriptionsPurger(account.UserId, cancellationToken).Map(_ => account))
            .Bind(account => eventsPurger(account.UserId, cancellationToken).Map(_ => account));

    private static Result<ValidStoredUser, AccountError> Removable(StoredUser user) => user switch
    {
        ValidStoredUser { Role: var role } when role.IsAdmin() => new AccountError.AdminNotRemovable(),
        ValidStoredUser valid => valid,
        NotAStoredUser => new AccountError.AccountNotFound()
    };

    // ParseAsEmail's message embeds the input, and validation messages get logged.
    private static Validation<PurgedAccount> ParseMessage(AccountDeleted message) =>
        message.UserId.ParseAsNonEmpty()
            .And(Email.IsEmail(message.Email)
                ? Validation<Email>.Valid(Email.FromString(message.Email))
                : Validation<Email>.Invalid("The deleted account's email is not a valid address"))
            .Map(data => new PurgedAccount(data.Item1, data.Item2));
}
