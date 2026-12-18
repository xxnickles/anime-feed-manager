using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;

namespace AnimeFeedManager.Features.User.Accounts;

[Widens]
public partial union RoleChangeError(AccountError, StorageError, DeliveryError);

public static class AdminRole
{
    /// <summary>
    /// Sets the role of <paramref name="targetId"/>; refuses the actor's own account. An unchanged role writes nothing,
    /// and only a grant queues the notification email.
    /// </summary>
    public static Task<Result<ValidStoredUser, RoleChangeError>> Change(
        NoEmptyString actorId,
        NoEmptyString targetId,
        UserRole role,
        ExistentUserGetterById userGetter,
        UserUpdater updater,
        DomainCollectionSender sender,
        CancellationToken cancellationToken) =>
        NotSelf(actorId, targetId)
            .MapError(error => (RoleChangeError)error)
            .WithOperationName(nameof(Change))
            .WithLogProperty(Telemetry.UserIdTag, targetId.ToString())
            .Bind(id => userGetter(id, cancellationToken))
            .Bind(Existing)
            .Bind(user => user.Role == role
                ? Task.FromResult(Result<ValidStoredUser, RoleChangeError>.Success(user))
                : Apply(user, role, updater, sender, cancellationToken));

    private static Task<Result<ValidStoredUser, RoleChangeError>> Apply(
        ValidStoredUser user,
        UserRole role,
        UserUpdater updater,
        DomainCollectionSender sender,
        CancellationToken cancellationToken) =>
        updater(user.Email, user.UserId, role, cancellationToken)
            .MapError(error => (RoleChangeError)error)
            .Map(_ => user with { Role = role })
            .BindWhen(
                updated => sender([new AdminRoleGranted(updated.Email)], cancellationToken).Map(_ => updated),
                updated => updated.Role.IsAdmin());

    private static Result<NoEmptyString, AccountError> NotSelf(NoEmptyString actorId, NoEmptyString targetId) =>
        actorId.Equals(targetId) ? new AccountError.OwnRoleUnchangeable() : targetId;

    private static Result<ValidStoredUser, AccountError> Existing(StoredUser user) => user switch
    {
        ValidStoredUser valid => valid,
        NotAStoredUser => new AccountError.AccountNotFound()
    };
}
