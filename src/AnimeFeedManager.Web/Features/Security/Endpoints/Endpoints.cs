using AnimeFeedManager.Web.Features.User;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class Endpoints
{
    internal static void MapSecurityEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/login", SecurityHandlers.StartSignIn);
        group.MapPost(SecurityHandlers.CompleteSignInRoute, SecurityHandlers.CompleteSignIn);
        group.MapPost("/register", SecurityHandlers.RequestRegistration);
        group.MapPost("/register/confirm", SecurityHandlers.StartRegistration);
        group.MapPost(SecurityHandlers.CompleteRegistrationRoute, SecurityHandlers.CompleteRegistration);
        group.MapPost("/recover", SecurityHandlers.RequestRecovery);
        group.MapPost("/recover/confirm", SecurityHandlers.StartRecovery);
        group.MapPost(SecurityHandlers.CompleteRecoveryRoute, SecurityHandlers.CompleteRecovery);
        group.MapGet("/logout", SecurityHandlers.Logout);

        group.MapPost(PasskeyList.RemoveRoute, PasskeyHandlers.RemovePasskeys).RequireAuthorization();
        group.MapPost(PasskeyList.RenameRoute, PasskeyHandlers.RenamePasskey).RequireAuthorization();
        group.MapPost(PasskeyList.AddRoute, PasskeyHandlers.StartAddPasskey).RequireAuthorization();
        group.MapPost(PasskeyHandlers.CompleteAddRoute, PasskeyHandlers.CompleteAddPasskey).RequireAuthorization();

        group.MapPost(AccountDeletionSection.DeleteRoute, AccountHandlers.DeleteOwnAccount).RequireAuthorization();
    }
}
