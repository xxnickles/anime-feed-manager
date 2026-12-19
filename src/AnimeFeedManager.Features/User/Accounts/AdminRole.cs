using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using static AnimeFeedManager.Features.User.Accounts.AccountNotices;

namespace AnimeFeedManager.Features.User.Accounts;

[Widens]
public partial union RoleChangeError(AccountError, StorageError, DeliveryError);

public sealed record GrantedAdmin(NoEmptyString UserId, Email Email);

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

    // ParseAsEmail's message embeds the input, and validation messages get logged.
    public static Validation<GrantedAdmin> ParseGrant(AdminRoleGranted message) =>
        message.UserId.ParseAsNonEmpty()
            .And(Email.IsEmail(message.Email)
                ? Validation<Email>.Valid(Email.FromString(message.Email))
                : Validation<Email>.Invalid("The granted admin's email is not a valid address"))
            .Map(data => new GrantedAdmin(data.Item1, data.Item2));

    extension<TError>(Task<Result<GrantedAdmin, TError>> notice)
    {
        /// <summary>Stores the notice outcome as an admin event; a failed event send is logged, never turned into a failure.</summary>
        public Task<Result<GrantedAdmin, TError>> ReportToAdmins(
            string userId,
            DomainCollectionSender sender,
            CancellationToken cancellationToken) =>
            notice
                .Bind(admin => SendKeeping(sender,
                    AdminEvent(EventTarget.LocalStorage, EventType.Completed, new AdminRoleGrantNotified(admin.UserId)),
                    Result<GrantedAdmin, TError>.Success(admin), cancellationToken))
                .BindOnError(error => SendKeeping(sender,
                    AdminEvent(EventTarget.Both, EventType.Error, new AdminRoleGrantNoticeFailed(userId)),
                    Result<GrantedAdmin, TError>.Failure(error), cancellationToken));
    }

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
                updated => sender([new AdminRoleGranted(updated.UserId, updated.Email)], cancellationToken).Map(_ => updated),
                updated => updated.Role.IsAdmin());

    private static Result<NoEmptyString, AccountError> NotSelf(NoEmptyString actorId, NoEmptyString targetId) =>
        actorId.Equals(targetId) ? new AccountError.OwnRoleUnchangeable() : targetId;

    private static Result<ValidStoredUser, AccountError> Existing(StoredUser user) => user switch
    {
        ValidStoredUser valid => valid,
        NotAStoredUser => new AccountError.AccountNotFound()
    };
}
