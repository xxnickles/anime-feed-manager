using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Web.BlazorComponents.Toast;
using AnimeFeedManager.Web.Features.User;
using Microsoft.AspNetCore.Components;
using Passwordless;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class PasskeyHandlers
{
    private const string Title = "Passkeys";
    private static readonly ActivitySource Source = new(Telemetry.WebSecuritySource);

    internal static async Task<RazorComponentResult> RemovePasskeys(
        [FromForm] RemovePasskeysViewModel viewModel,
        HttpContext httpContext,
        IPasswordlessClient passwordlessClient,
        ILogger<PasskeysPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.PasskeysRemoveSpan);
        return await httpContext.GetPasskeySession()
            .Bind(session => UserPasskeys.Remove(
                    session.UserId,
                    viewModel.CredentialIds,
                    session.Credential,
                    passwordlessClient,
                    cancellationToken)
                .Map(removal => (Session: session, Removal: removal)))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                result =>
                [
                    PasskeyList.AsRenderFragment(result.Removal.Remaining, result.Session.Credential),
                    RemovalToast(result.Removal)
                ],
                error => error.ToContent(),
                Title);
    }

    private static RenderFragment RemovalToast(PasskeyRemoval removal) =>
        (removal.Removed.Length, removal.NotRemoved.Length) switch
        {
            (var removed, 0) => Notifications.CreateNotificationToast(Title,
                Notifications.TextBody($"Removed {Count(removed)}")),
            (0, _) => Notifications.CreateNotificationToast(Title,
                Notifications.TextBody("No passkeys were removed. Please try again."), ToastType.Warning),
            (var removed, var notRemoved) => Notifications.CreateNotificationToast(Title,
                Notifications.TextBody($"Removed {Count(removed)}; {Count(notRemoved)} couldn't be removed. Please try again."),
                ToastType.Warning)
        };

    private static string Count(int passkeys) => passkeys == 1 ? "1 passkey" : $"{passkeys} passkeys";
}
