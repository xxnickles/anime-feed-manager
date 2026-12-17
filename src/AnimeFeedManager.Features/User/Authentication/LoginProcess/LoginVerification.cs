using AnimeFeedManager.Features.User.Passkeys;
using Passwordless;

namespace AnimeFeedManager.Features.User.Authentication.LoginProcess;

/// <summary>A sign-in Passwordless verified: the user and the passkey that signed.</summary>
public sealed record VerifiedSignIn(NoEmptyString UserId, CredentialId CredentialId);

public static class LoginVerification
{
    /// <summary>Verifies the sign-in token; fails when Passwordless doesn't name both the user and the passkey.</summary>
    public static async Task<Result<VerifiedSignIn, AuthError>> VerifyUser(
        IPasswordlessClient passwordlessClient,
        string token,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var verifiedUser = await passwordlessClient.VerifyAuthenticationTokenAsync(token, cancellationToken);
            return verifiedUser switch
            {
                { Success: false } => new AuthError.UserNotVerified(),
                { UserId: var userId } when string.IsNullOrWhiteSpace(userId) => new AuthError.UnusableVerification(),
                { CredentialId: null or [] } => new AuthError.UnusableVerification(),
                _ => new VerifiedSignIn(NoEmptyString.FromString(verifiedUser.UserId),
                    CredentialId.FromBytes(verifiedUser.CredentialId))
            };
        }
        catch (PasswordlessApiException e)
        {
            return new AuthError.PasswordlessFailure(e);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new AuthError.RequestFailed(e);
        }
    }
}