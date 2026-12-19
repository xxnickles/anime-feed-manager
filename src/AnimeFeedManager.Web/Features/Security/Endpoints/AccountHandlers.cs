using AnimeFeedManager.Shared.Types;
using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Accounts.Storage.Stores;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Web.Features.Admin;
using AnimeFeedManager.Web.Features.Tv.Endpoints;
using AnimeFeedManager.Web.Features.User;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class AccountHandlers
{
    private const string Title = "Delete account";
    private static readonly ActivitySource Source = new(Telemetry.WebSecuritySource);

    /// <summary>Deletes the signed-in account, then signs out and goes home; admins are refused.</summary>
    internal static async Task<IResult> DeleteOwnAccount(
        [FromForm] Noop noop,
        HttpContext httpContext,
        ITableClientFactory tableClientFactory,
        IDomainPostman domainPostman,
        ILogger<PasskeysPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.AccountDeleteSpan);
        return await SignedInUserId(httpContext)
            .Bind(userId => AccountDeletion.Delete(
                userId,
                tableClientFactory.TableStorageExistentUserGetterById(),
                domainPostman.SendMessages,
                tableClientFactory.TableStorageUserRowRemover(),
                cancellationToken))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .Tap(_ => httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme))
            .MatchToValue(
                IResult (_) => SecurityHandlers.Redirect(httpContext, "/"),
                error => error.ToErrorResult(Title));
    }

    private static Result<NoEmptyString, AccountActionError> SignedInUserId(HttpContext httpContext) =>
        httpContext.GetCurrentUser() switch
        {
            AuthenticatedUser user => user.UserId,
            Anonymous => Result<NoEmptyString, AccountActionError>.Failure(new UserIsAnonymous())
        };
}
