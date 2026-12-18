using AnimeFeedManager.Features.User.Authentication.Events;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;
using IdHelpers = AnimeFeedManager.Features.Common.IdHelpers;

namespace AnimeFeedManager.Features.User.Authentication.RegistrationProcess;

[Widens]
public partial union RequestRegistrationLinkError(ValidationError, AuthError, DeliveryError);

[Widens]
public partial union IssueRegistrationLinkError(ValidationError, StorageError, Warning);

/// <summary>Whether another registration request for <paramref name="email"/> is allowed right now.</summary>
public delegate bool RegistrationRequestPermit(Email email);

public sealed record RegistrationLinkIssued(NewRegistration Registration, EmailLinkToken Token, DateTimeOffset ExpiresAt);

/// <summary>A registration link that exists and has not expired.</summary>
public sealed record UsableRegistrationLink(EmailLinkTokenHash Hash, NewRegistration Registration, ETag ETag);

/// <summary>Email-first registration: the account is created only from an emailed link, which proves the address.</summary>
public static class RegistrationLink
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(15);

    /// <summary>Queues a registration request without checking for an account, so callers can't tell whether one exists.</summary>
    public static Task<Result<Unit, RequestRegistrationLinkError>> RequestLink(
        string email,
        RegistrationRequestPermit permit,
        DomainCollectionSender sender,
        CancellationToken cancellationToken) =>
        ParseEmail(email)
            .AsResult()
            .MapError(error => (RequestRegistrationLinkError)error)
            .WithOperationName(nameof(RequestLink))
            .Bind(validEmail => Permitted(validEmail, permit))
            .Bind(validEmail => sender([new RegistrationLinkRequested(validEmail)], cancellationToken));

    /// <summary>Stores a link with the new account's id; fails with a <see cref="Warning"/> when the email is already registered.</summary>
    public static Task<Result<RegistrationLinkIssued, IssueRegistrationLinkError>> IssueLink(
        string email,
        ExistentUserGetterByEmail userGetter,
        RegistrationLinkSaver saver,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ParseEmail(email)
            .AsResult()
            .MapError(error => (IssueRegistrationLinkError)error)
            .WithOperationName(nameof(IssueLink))
            .Bind(validEmail => userGetter(validEmail, cancellationToken)
                .Map(user => (Email: validEmail, User: user)))
            .Bind(found => Unregistered(found.Email, found.User))
            .Bind(validEmail => Issue(validEmail, saver, now, cancellationToken));

    /// <summary>Read-only check; never consumes the link.</summary>
    public static Task<Result<UsableRegistrationLink, RegistrationError>> Inspect(
        string token,
        RegistrationLinkGetter getter,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        EmailLinkToken.Parse(token)
            .AsResult()
            .MapError(_ => (RegistrationError)(AuthError)new AuthError.EmailLinkInvalid())
            .WithOperationName(nameof(Inspect))
            .Bind(parsed => getter(parsed.Hash, cancellationToken)
                .Map(link => (Hash: parsed.Hash, Link: link)))
            .Bind(found => ToUsable(found.Link, found.Hash, now));

    /// <summary>
    /// Consumes the link and returns the registration it was issued for; fails with
    /// <see cref="AuthError.EmailLinkInvalid"/> when the passkey was created for a different email or id.
    /// </summary>
    public static Task<Result<NewRegistration, RegistrationError>> Redeem(
        string token,
        NewRegistration attested,
        RegistrationLinkGetter getter,
        EmailLinkConsumer consumer,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        Inspect(token, getter, now, cancellationToken)
            .WithOperationName(nameof(Redeem))
            .WithLogProperty(Telemetry.UserIdTag, link => link.Registration.UserId.ToString())
            .Bind(link => MadeFor(link, attested))
            .Bind(link => consumer(link.Hash, link.ETag, cancellationToken)
                .MapError(LostRaceAsInvalid)
                .Map(_ => link.Registration));

    private static Result<UsableRegistrationLink, AuthError> MadeFor(UsableRegistrationLink link,
        NewRegistration attested) =>
        link.Registration == attested ? link : new AuthError.EmailLinkInvalid();

    private static Result<Email, Warning> Unregistered(Email email, StoredUser user) => user switch
    {
        ValidStoredUser => Warning.Create("The registration email already has an account"),
        NotAStoredUser => email
    };

    // The user id is fixed here so a retried passkey prompt targets the same user handle,
    // letting authenticators replace the earlier credential instead of keeping a dead one.
    private static Task<Result<RegistrationLinkIssued, StorageError>> Issue(
        Email email,
        RegistrationLinkSaver saver,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var registration = new NewRegistration(email, NoEmptyString.FromString(IdHelpers.GetUniqueId()));
        var token = EmailLinkToken.New();
        var expiresAt = now + LinkLifetime;
        return saver(token.Hash, registration.Email, registration.UserId, expiresAt, cancellationToken)
            .Map(_ => new RegistrationLinkIssued(registration, token, expiresAt));
    }

    private static Result<UsableRegistrationLink, AuthError> ToUsable(StoredRegistrationLink link,
        EmailLinkTokenHash hash, DateTimeOffset now) => link switch
    {
        FoundRegistrationLink found when found.ExpiresAt > now =>
            new UsableRegistrationLink(hash, new NewRegistration(found.Email, found.UserId), found.ETag),
        FoundRegistrationLink => new AuthError.EmailLinkExpired(),
        NoRegistrationLink => new AuthError.EmailLinkInvalid()
    };

    private static RegistrationError LostRaceAsInvalid(StorageError error) =>
        error.IsLostRace() ? (AuthError)new AuthError.EmailLinkInvalid() : error;

    // ParseAsEmail's message embeds the input, and validation messages get logged.
    private static Validation<Email> ParseEmail(string email) => Email.IsEmail(email)
        ? Validation<Email>.Valid(Email.FromString(email))
        : Validation<Email>.Invalid("The registration email is not a valid address");

    private static Result<Email, AuthError> Permitted(Email email, RegistrationRequestPermit permit) =>
        permit(email) ? email : new AuthError.EmailLinkRateLimited();
}
