using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;

namespace AnimeFeedManager.Features.User.Authentication.RegistrationProcess;

public static class UserRegistration
{
    /// <summary>Validates the email and picks the new user's id; fails when the email is already registered.</summary>
    public static Task<Result<NewRegistration, RegistrationError>> Start(
        string email,
        ExistentUserGetterByEmail userGetter,
        CancellationToken cancellationToken) =>
        email.AsUserRegistration()
            .MapError(error => (RegistrationError)error)
            .WithOperationName(nameof(Start))
            .Bind(registration => EnsureNotRegistered(registration, userGetter, cancellationToken));

    /// <summary>
    /// Claims the email, stores the verified passkey, then writes the user row that makes the account reachable.
    /// An existing email always fails, so a passkey-less account is reachable only through recovery.
    /// </summary>
    public static Task<Result<ValidStoredUser, RegistrationError>> Complete(
        NewRegistration registration,
        StoredPasskey passkey,
        UserEmailIndexAdder indexAdder,
        UserEmailIndexReplacer indexReplacer,
        ExistentUserGetterByEmail userGetter,
        PasskeyAdder passkeyAdder,
        UserUpdater updater,
        DomainCollectionSender domainPostman,
        CancellationToken cancellationToken) =>
        ClaimEmail(registration, indexAdder, indexReplacer, userGetter, cancellationToken)
            .WithOperationName(nameof(Complete))
            .WithLogProperty(Telemetry.UserIdTag, registration.UserId.ToString())
            .AddPasskey(passkey, passkeyAdder, cancellationToken)
            .SaveUser(updater, cancellationToken)
            .SendEvents(domainPostman, cancellationToken);

    extension(Task<Result<NewRegistration, RegistrationError>> process)
    {
        private Task<Result<NewRegistration, RegistrationError>> AddPasskey(StoredPasskey passkey,
            PasskeyAdder passkeyAdder, CancellationToken cancellationToken) =>
            process.Bind(registration => passkeyAdder(registration.UserId, passkey, cancellationToken)
                .MapError(AsRegistrationError)
                .Map(_ => registration));

        private Task<Result<ValidStoredUser, RegistrationError>> SaveUser(UserUpdater updater,
            CancellationToken cancellationToken) =>
            process.Bind(registration =>
            {
                var role = UserRole.User();
                return updater(registration.Email, registration.UserId, role, cancellationToken)
                    .Map(_ => new ValidStoredUser(registration.Email, registration.UserId, role));
            });
    }

    private static Task<Result<NewRegistration, RegistrationError>> ClaimEmail(
        NewRegistration registration,
        UserEmailIndexAdder indexAdder,
        UserEmailIndexReplacer indexReplacer,
        ExistentUserGetterByEmail userGetter,
        CancellationToken cancellationToken) =>
        indexAdder(registration.Email, registration.UserId, cancellationToken)
            .Map(_ => registration)
            .MapError(error => (RegistrationError)error)
            .BindOnErrorWhen(
                _ => TakeOverStaleClaim(registration, indexReplacer, userGetter, cancellationToken),
                error => error.Value is StorageError.AlreadyExists);

    // The claim is stale when its user row is missing: an earlier registration stopped part-way.
    private static Task<Result<NewRegistration, RegistrationError>> TakeOverStaleClaim(
        NewRegistration registration,
        UserEmailIndexReplacer indexReplacer,
        ExistentUserGetterByEmail userGetter,
        CancellationToken cancellationToken) =>
        EnsureNotRegistered(registration, userGetter, cancellationToken)
            .Bind(_ => indexReplacer(registration.Email, registration.UserId, cancellationToken)
                .Map(_ => registration));

    private static Task<Result<NewRegistration, RegistrationError>> EnsureNotRegistered(
        NewRegistration registration,
        ExistentUserGetterByEmail userGetter,
        CancellationToken cancellationToken) =>
        userGetter(registration.Email, cancellationToken)
            .MapError(error => (RegistrationError)error)
            .Bind(user => NotRegistered(user, registration));

    private static Result<NewRegistration, AuthError> NotRegistered(StoredUser user, NewRegistration registration) =>
        user switch
        {
            ValidStoredUser existing => new AuthError.UserAlreadyExists(existing.Email),
            NotAStoredUser => registration
        };

    private static RegistrationError AsRegistrationError(StorageError error) =>
        error is StorageError.AlreadyExists ? (AuthError)new AuthError.PasskeyAlreadyRegistered() : error;
}
