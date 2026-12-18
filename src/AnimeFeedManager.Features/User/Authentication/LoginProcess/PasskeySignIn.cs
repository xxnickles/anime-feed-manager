using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;

namespace AnimeFeedManager.Features.User.Authentication.LoginProcess;

[Widens]
public partial union SignInError(AuthError, StorageError);

/// <summary>A sign-in the passkey handler verified, with the passkey state it changed.</summary>
public sealed record VerifiedPasskeyUse(NoEmptyString UserId, CredentialId CredentialId, uint SignCount, bool IsBackedUp);

/// <summary>The signed-in user and the passkey that signed.</summary>
public sealed record SignedInUser(ValidStoredUser User, CredentialId CredentialId);

public static class PasskeySignIn
{
    /// <summary>Loads the user, then writes back the passkey's use; a failed write fails the sign-in.</summary>
    public static Task<Result<SignedInUser, SignInError>> Complete(
        VerifiedPasskeyUse use,
        DateTimeOffset now,
        ExistentUserGetterById userGetter,
        PasskeyUseRecorder recorder,
        CancellationToken cancellationToken) =>
        userGetter(use.UserId, cancellationToken)
            .MapError(error => (SignInError)error)
            .WithOperationName(nameof(Complete))
            .WithLogProperty(Telemetry.UserIdTag, use.UserId.ToString())
            .Bind(user => AsSignedIn(user, use.CredentialId))
            .Bind(signedIn => recorder(use.UserId, use.CredentialId, use.SignCount, use.IsBackedUp, now,
                    cancellationToken)
                .Map(_ => signedIn));

    private static Result<SignedInUser, AuthError> AsSignedIn(StoredUser user, CredentialId credentialId) => user switch
    {
        ValidStoredUser valid => new SignedInUser(valid, credentialId),
        NotAStoredUser => new AuthError.UserNotFound()
    };
}
