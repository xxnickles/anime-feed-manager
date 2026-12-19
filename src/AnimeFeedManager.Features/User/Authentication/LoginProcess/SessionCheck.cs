using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;

namespace AnimeFeedManager.Features.User.Authentication.LoginProcess;

/// <summary>What a signed-in session claims about its user.</summary>
public sealed record SessionClaims(NoEmptyString UserId, CredentialId CredentialId, UserRole Role);

public closed record SessionStatus;

public sealed record SessionCurrent : SessionStatus;

public sealed record SessionRevoked(string Reason) : SessionStatus;

public static class SessionCheck
{
    /// <summary>Revokes the session when its user is gone, its role changed or the passkey it signed in with was removed.</summary>
    public static Task<Result<SessionStatus, StorageError>> Run(
        SessionClaims session,
        ExistentUserGetterById userGetter,
        UserPasskeyGetter passkeyGetter,
        CancellationToken cancellationToken) =>
        userGetter(session.UserId, cancellationToken)
            .WithOperationName(nameof(SessionCheck))
            .WithLogProperty(Telemetry.UserIdTag, session.UserId.ToString())
            .Bind(user => user switch
            {
                ValidStoredUser { Role: var role } when role == session.Role =>
                    passkeyGetter(session.UserId, session.CredentialId, cancellationToken).Map(StatusOf),
                ValidStoredUser => Revoked("role changed"),
                NotAStoredUser => Revoked("user removed")
            });

    private static SessionStatus StatusOf(PasskeyLookup lookup) => lookup switch
    {
        FoundPasskey => new SessionCurrent(),
        NoPasskey => new SessionRevoked("passkey removed")
    };

    private static Task<Result<SessionStatus, StorageError>> Revoked(string reason) =>
        Task.FromResult(Result<SessionStatus, StorageError>.Success(new SessionRevoked(reason)));
}
