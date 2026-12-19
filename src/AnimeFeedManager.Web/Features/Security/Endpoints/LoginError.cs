using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.LoginProcess;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class SignInErrorContent
{
    extension(SignInError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            AuthError auth => auth.ToContent(),
            StorageError storage => storage.ToContent()
        };
    }
}
