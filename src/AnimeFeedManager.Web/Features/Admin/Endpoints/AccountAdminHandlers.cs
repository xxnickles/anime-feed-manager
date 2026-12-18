using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Accounts.Storage.Stores;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using AnimeFeedManager.Shared.Types;
using AnimeFeedManager.Web.BlazorComponents.Toast;
using AnimeFeedManager.Web.Features.Admin.AccountCards;
using AnimeFeedManager.Web.Features.Admin.Accounts;
using AnimeFeedManager.Web.Features.Security;
using AnimeFeedManager.Web.Features.Tv.Endpoints;
using AnimeFeedManager.Web.Htmx.Static;
using Microsoft.AspNetCore.Components;

namespace AnimeFeedManager.Web.Features.Admin.Endpoints;

internal static class AccountAdminHandlers
{
    private const string AccountTitle = "Account";
    private static readonly ActivitySource Source = new(Telemetry.WebAdminSource);

    internal static async Task<RazorComponentResult> TriggerEmailLinkCleanup(
        [FromForm] Noop noop,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<EmailLinkCleanupTrigger> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.TriggerEmailLinkCleanupSpan);
        return await domainPostman.SendMessages([new RunEmailLinkCleanup()], cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentNotification(new Noop(), error => error.ToContent())
            .For<EmailLinkCleanupTrigger>();
    }

    /// <summary>Navigates to the matching account's page; no match keeps the row with an info toast.</summary>
    internal static async Task<IResult> FindAccount(
        [FromForm] AccountFinderViewModel viewModel,
        HttpContext httpContext,
        [FromServices] ITableClientFactory tableClientFactory,
        [FromServices] ILogger<AccountFinder> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.FindAccountSpan);
        return await AccountSearch.ByEmail(
                viewModel.Email,
                tableClientFactory.TableStorageExistentUserGetterByEmail(),
                tableClientFactory.TableStorageUserPasskeysGetter(),
                cancellationToken)
            .MapError(error => (AccountActionError)error)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .MatchToValue(
                lookup => lookup switch
                {
                    FoundAccount found => GoTo(httpContext, AccountRoutes.Page(found.Account.UserId)),
                    NoAccount => new[]
                    {
                        AccountFinder.AsRenderFragment(viewModel),
                        Notifications.CreateNotificationToast(AccountTitle,
                            Notifications.TextBody("No account matches this email."), ToastType.Info)
                    }.AggregateComponents(StatusCodes.Status200OK)
                },
                error => error.ToErrorResult(AccountFinder.ErrorNotificationTitle));
    }

    internal static async Task<RazorComponentResult> ChangeAccountRole(
        [FromForm] AccountRoleViewModel viewModel,
        HttpContext httpContext,
        [FromServices] ITableClientFactory tableClientFactory,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<AccountPanel> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.ChangeAccountRoleSpan);
        var userGetter = tableClientFactory.TableStorageExistentUserGetterById();
        return await ActorId(httpContext)
            .Bind(actorId => ParseUserId(viewModel.UserId).Map(targetId => (actorId, targetId)))
            .Bind(ids => AdminRole.Change(
                ids.actorId,
                ids.targetId,
                viewModel.Grant ? UserRole.Admin() : UserRole.User(),
                userGetter,
                tableClientFactory.TableStorageUserUpdater(),
                domainPostman.SendMessages,
                cancellationToken))
            .Bind(user => AccountSearch.ById(user.UserId, userGetter,
                tableClientFactory.TableStorageUserPasskeysGetter(), cancellationToken))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                lookup =>
                [
                    lookup switch
                    {
                        FoundAccount found => AccountPanel.AsRenderFragment(found.Account, false),
                        NoAccount => AccountRemoved.AsRenderFragment()
                    },
                    Notifications.CreateNotificationToast(AccountTitle, Notifications.TextBody(viewModel.Grant
                        ? "Admin access granted; the owner will be emailed."
                        : "Admin access revoked."))
                ],
                error => error.ToContent(),
                AccountTitle);
    }

    internal static async Task<RazorComponentResult> RemoveAccount(
        [FromForm] AccountRemovalViewModel viewModel,
        [FromServices] ITableClientFactory tableClientFactory,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<AccountPanel> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.RemoveAccountSpan);
        return await ParseUserId(viewModel.UserId)
            .Bind(userId => AccountDeletion.Delete(
                userId,
                tableClientFactory.TableStorageExistentUserGetterById(),
                domainPostman.SendMessages,
                tableClientFactory.TableStorageUserRowRemover(),
                cancellationToken))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                _ =>
                [
                    AccountRemoved.AsRenderFragment(),
                    Notifications.CreateNotificationToast(AccountTitle,
                        Notifications.TextBody("Account removed; its data is being deleted."))
                ],
                error => error.ToContent(),
                AccountTitle);
    }

    private static Result<NoEmptyString, AccountActionError> ActorId(HttpContext httpContext) =>
        httpContext.GetCurrentUser() switch
        {
            AuthenticatedUser user => user.UserId,
            Anonymous => Result<NoEmptyString, AccountActionError>.Failure(new UserIsAnonymous())
        };

    private static Result<NoEmptyString, AccountActionError> ParseUserId(string userId) =>
        userId.ParseAsNonEmpty()
            .AsResult()
            .MapError(error => (AccountActionError)(ValidationError)error);

    // HX-Redirect, not HX-Location: htmx follows HX-Location without HX-Boosted, so the page would render as a
    // shell-less Partial fragment.
    private static IResult GoTo(HttpContext httpContext, string localPath)
    {
        if (!httpContext.IsHtmxRequest())
            return Results.LocalRedirect(localPath);

        httpContext.Response.HxRedirect(localPath);
        return Results.Ok();
    }
}
