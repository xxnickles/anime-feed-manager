using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Shared.Types;
using AnimeFeedManager.Web.Features.Tv.Endpoints;

namespace AnimeFeedManager.Web.Features.Security;

[Widens<PasskeyRemovalError>]
internal partial union PasskeysError(UserIsAnonymous, ValidationError, AuthError);

internal sealed record PasskeySession(NoEmptyString UserId, CredentialId Credential);

internal static class PasskeySessions
{
    internal static Result<PasskeySession, PasskeysError> GetPasskeySession(this HttpContext context) =>
        context.GetCurrentUser() switch
        {
            AuthenticatedUser user => context.User.GetSessionCredential()
                .AsResult()
                .MapError(error => (PasskeysError)error)
                .Map(credential => new PasskeySession(user.UserId, credential)),
            Anonymous => (PasskeysError)new UserIsAnonymous()
        };

    extension(PasskeysError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            UserIsAnonymous anonymous => anonymous.ToContent(),
            ValidationError validation => validation.ToContent(),
            AuthError auth => auth.ToContent()
        };
    }
}
