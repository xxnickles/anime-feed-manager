using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Recovery.Events;
using AnimeFeedManager.Features.User.Recovery.Storage.Stores;

namespace AnimeFeedManager.Features.User.Recovery;

[Widens]
public partial union IssueRecoveryLinkError(ValidationError, StorageError, Warning);

[Widens]
public partial union RecoveryLinkError(StorageError, AuthError);

[Widens]
public partial union RequestRecoveryLinkError(ValidationError, AuthError, DeliveryError);

/// <summary>Whether another recovery request for <paramref name="email"/> is allowed right now.</summary>
public delegate bool RecoveryRequestPermit(Email email);

public sealed record RecoveryLinkIssued(Email Email, NoEmptyString UserId, RecoveryToken Token, DateTimeOffset ExpiresAt);

/// <summary>A recovery link that exists and has not expired.</summary>
public sealed record UsableRecoveryLink(RecoveryTokenHash Hash, NoEmptyString UserId, ETag ETag);

public static class PasskeyRecovery
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(15);

    /// <summary>Queues a recovery request without checking for an account, so callers can't tell whether one exists.</summary>
    public static Task<Result<Unit, RequestRecoveryLinkError>> RequestLink(
        string email,
        RecoveryRequestPermit permit,
        DomainCollectionSender sender,
        CancellationToken cancellationToken) =>
        ParseEmail(email)
            .AsResult()
            .MapError(error => (RequestRecoveryLinkError)error)
            .WithOperationName(nameof(RequestLink))
            .Bind(validEmail => Permitted(validEmail, permit))
            .Bind(validEmail => sender([new PasskeyRecoveryRequested(validEmail)], cancellationToken));

    /// <summary>Stores a new link for the account behind <paramref name="email"/>; fails with a <see cref="Warning"/> when there is none.</summary>
    public static Task<Result<RecoveryLinkIssued, IssueRecoveryLinkError>> IssueLink(
        string email,
        ExistentUserGetterByEmail userGetter,
        RecoveryLinkSaver saver,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ParseEmail(email)
            .AsResult()
            .MapError(error => (IssueRecoveryLinkError)error)
            .WithOperationName(nameof(IssueLink))
            .Bind(validEmail => userGetter(validEmail, cancellationToken))
            .Bind(user => ToRecoverableUser(user))
            .Bind(user => Issue(user, saver, now, cancellationToken));

    /// <summary>Read-only check; never consumes the link.</summary>
    public static Task<Result<UsableRecoveryLink, RecoveryLinkError>> Inspect(
        string token,
        RecoveryLinkGetter getter,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        RecoveryToken.Parse(token)
            .AsResult()
            .MapError(_ => (RecoveryLinkError)(AuthError)new AuthError.RecoveryLinkInvalid())
            .WithOperationName(nameof(Inspect))
            .Bind(parsed => getter(parsed.Hash, cancellationToken)
                .Map(link => (Hash: parsed.Hash, Link: link)))
            .Bind(found => ToUsable(found.Link, found.Hash, now));

    /// <summary>The user a usable link recovers; read-only, so the passkey creation options can be built for them.</summary>
    public static Task<Result<ValidStoredUser, RecoveryLinkError>> Enrollee(
        string token,
        RecoveryLinkGetter getter,
        ExistentUserGetterById userGetter,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        Inspect(token, getter, now, cancellationToken)
            .WithOperationName(nameof(Enrollee))
            .Bind(link => FindLinkUser(link, userGetter, cancellationToken));

    /// <summary>
    /// Consumes the link and stores <paramref name="passkey"/> for its user; fails with
    /// <see cref="AuthError.RecoveryLinkInvalid"/> when the passkey was created for someone else.
    /// </summary>
    public static Task<Result<ValidStoredUser, RecoveryLinkError>> Confirm(
        string token,
        NoEmptyString passkeyOwner,
        StoredPasskey passkey,
        RecoveryLinkGetter getter,
        RecoveryLinkConsumer consumer,
        ExistentUserGetterById userGetter,
        PasskeyAdder passkeyAdder,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        Inspect(token, getter, now, cancellationToken)
            .WithOperationName(nameof(Confirm))
            .WithLogProperty(Telemetry.UserIdTag, link => link.UserId.ToString())
            .Bind(link => OwnedBy(link, passkeyOwner))
            .Consume(consumer, cancellationToken)
            .Bind(link => FindLinkUser(link, userGetter, cancellationToken))
            .Bind(user => UserPasskeys.Add(user.UserId, passkey, passkeyAdder, cancellationToken)
                .MapError(AsLinkError)
                .Map(_ => user));

    /// <summary>Deletes links that expired before <paramref name="now"/>; returns how many.</summary>
    public static Task<Result<int, StorageError>> RemoveExpiredLinks(
        ExpiredRecoveryLinksRemover remover,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        remover(now, cancellationToken);

    extension(Task<Result<UsableRecoveryLink, RecoveryLinkError>> link)
    {
        private Task<Result<UsableRecoveryLink, RecoveryLinkError>> Consume(RecoveryLinkConsumer consumer,
            CancellationToken cancellationToken) =>
            link.Bind(usable => consumer(usable.Hash, usable.ETag, cancellationToken)
                .MapError(LostRaceAsInvalid)
                .Map(_ => usable));
    }

    private static Result<UsableRecoveryLink, AuthError> OwnedBy(UsableRecoveryLink link, NoEmptyString passkeyOwner) =>
        link.UserId.Equals(passkeyOwner) ? link : new AuthError.RecoveryLinkInvalid();

    private static Task<Result<ValidStoredUser, RecoveryLinkError>> FindLinkUser(UsableRecoveryLink link,
        ExistentUserGetterById userGetter, CancellationToken cancellationToken) =>
        userGetter(link.UserId, cancellationToken)
            .MapError(error => (RecoveryLinkError)error)
            .Bind(user => AsRecoverableUser(user));

    private static Result<ValidStoredUser, AuthError> AsRecoverableUser(StoredUser user) => user switch
    {
        ValidStoredUser valid => valid,
        NotAStoredUser => new AuthError.UserNotFound()
    };

    private static RecoveryLinkError AsLinkError(PasskeyAddError error) =>
        error switch
        {
            AuthError auth => auth,
            StorageError storage => storage
        };

    // ParseAsEmail's message embeds the input, and validation messages get logged.
    private static Validation<Email> ParseEmail(string email) => Email.IsEmail(email)
        ? Validation<Email>.Valid(Email.FromString(email))
        : Validation<Email>.Invalid("The recovery email is not a valid address");

    private static Result<Email, AuthError> Permitted(Email email, RecoveryRequestPermit permit) =>
        permit(email) ? email : new AuthError.RecoveryRateLimited();

    private static Result<ValidStoredUser, Warning> ToRecoverableUser(StoredUser user) => user switch
    {
        ValidStoredUser valid => valid,
        NotAStoredUser => Warning.Create("No account matches the recovery request")
    };

    private static Task<Result<RecoveryLinkIssued, StorageError>> Issue(
        ValidStoredUser user,
        RecoveryLinkSaver saver,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var token = RecoveryToken.New();
        var expiresAt = now + LinkLifetime;
        return saver(token.Hash, user.UserId, expiresAt, cancellationToken)
            .Map(_ => new RecoveryLinkIssued(user.Email, user.UserId, token, expiresAt));
    }

    private static Result<UsableRecoveryLink, AuthError> ToUsable(StoredRecoveryLink link, RecoveryTokenHash hash,
        DateTimeOffset now) => link switch
    {
        FoundRecoveryLink found when found.ExpiresAt > now => new UsableRecoveryLink(hash, found.UserId, found.ETag),
        FoundRecoveryLink => new AuthError.RecoveryLinkExpired(),
        NoRecoveryLink => new AuthError.RecoveryLinkInvalid()
    };

    // Another request consumed the link between the read and the delete.
    private static RecoveryLinkError LostRaceAsInvalid(StorageError error) =>
        error is StorageError.Conflict or StorageError.NotFound
            ? (AuthError)new AuthError.RecoveryLinkInvalid()
            : error;
}
