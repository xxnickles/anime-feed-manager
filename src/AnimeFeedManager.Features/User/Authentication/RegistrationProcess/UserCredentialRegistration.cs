using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using Passwordless;

namespace AnimeFeedManager.Features.User.Authentication.RegistrationProcess;

public static class UserCredentialRegistration
{
    /// <summary>Requests a Passwordless register token for an existing user.</summary>
    internal static Task<Result<UserRegistrationResult, AuthError>> TryToCreate(
        StoredUser storedUser,
        IPasswordlessClient passwordlessClient,
        CancellationToken cancellationToken
    )
    {
        return storedUser switch
        {
            ValidStoredUser u => TryToGetCredential(u, passwordlessClient, cancellationToken),
            NotAStoredUser => Task.FromResult<Result<UserRegistrationResult, AuthError>>(new AuthError.UserNotFound())
        };
    }

    private static async Task<Result<UserRegistrationResult, AuthError>> TryToGetCredential(
        ValidStoredUser storedUser,
        IPasswordlessClient passwordlessClient,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await passwordlessClient.CreateRegisterTokenAsync(new RegisterOptions(storedUser.UserId, storedUser.Email)
            {
                Aliases = [storedUser.Email]
            }, cancellationToken);

            return new UserRegistrationResult(storedUser.Email, storedUser.UserId, result);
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