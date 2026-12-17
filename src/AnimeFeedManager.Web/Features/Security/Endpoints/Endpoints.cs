using AnimeFeedManager.Web.Features.User;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class Endpoints
{
    internal static void MapSecurityEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/create-token", SecurityHandlers.CreateToken);
        group.MapPost("/login", SecurityHandlers.LoginUser);
        group.MapPost("/recover", SecurityHandlers.RequestRecovery);
        group.MapPost("/recover/confirm", SecurityHandlers.ConfirmRecovery);
        group.MapGet("/logout", SecurityHandlers.Logout);
        group.MapPost(PasskeyList.RemoveRoute, PasskeyHandlers.RemovePasskeys)
            .RequireAuthorization();
    }
}