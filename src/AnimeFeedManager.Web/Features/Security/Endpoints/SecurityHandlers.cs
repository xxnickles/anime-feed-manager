using System.Security.Claims;
using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.LoginProcess;
using AnimeFeedManager.Features.User.Authentication.Queries;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Features.User.Recovery.Storage.Stores;
using AnimeFeedManager.Web.Htmx.Static;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Passwordless;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class SecurityHandlers
{
    private static readonly ActivitySource Source = new(Telemetry.WebSecuritySource);

    internal static async Task<RazorComponentResult> CreateToken(
        [FromForm] RegisterViewModel viewModel,
        ITableClientFactory tableClientFactory,
        IPasswordlessClient passwordlessClient,
        IDomainPostman domainPostman,
        ILogger<RegisterPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.RegisterSpan);
        return await UserRegistration.TryToRegister(
                viewModel.DisplayName,
                viewModel.Email,
                passwordlessClient,
                tableClientFactory.TableStorageUserUpdater(),
                tableClientFactory.TableStorageExistentUserGetterByEmail(),
                domainPostman.SendMessages,
                cancellationToken)
            .Map(result =>
            {
                viewModel.Token = result.Token.Token;
                viewModel.UserId = result.UserId;
                return viewModel;
            })
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                model => [RegistrationForm.SuccessFragment(model)],
                error => error.ToContent(),
                content => [RegistrationForm.ErrorFragment(viewModel, content.Message)]
            );
    }

    internal static async Task<IResult> LoginUser(
        [FromForm] LoginViewModel viewModel,
        HttpContext httpContext,
        IPasswordlessClient passwordlessClient,
        ITableClientFactory tableClientFactory,
        ILogger<LoginPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.LoginSpan);
        return await LoginVerification.VerifyUser(passwordlessClient, viewModel.Token, cancellationToken)
            .MapError(error => (LoginError)error)
            .Bind(id => Users.GetById(
                    tableClientFactory.TableStorageExistentUserGetterById(),
                    id,
                    cancellationToken))
            .Bind(TryToCreatePrincipal)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .Tap(principal => httpContext.SignInAsync(
                principal,
                new AuthenticationProperties { IsPersistent = true }))
            .MatchToValue(
                IResult (_) => Redirect(httpContext, LocalReturnUrl(viewModel.ReturnUrl)),
                error =>
                {
                    var content = error.ToContent();
                    return new[] { LoginForm.ErrorFragment(viewModel, content.Message) }
                        .AggregateComponents(content.StatusCode);
                });
    }

    internal static async Task<RazorComponentResult> RequestRecovery(
        [FromForm] RecoverRequestViewModel viewModel,
        IDomainPostman domainPostman,
        ILogger<RecoverPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.RecoveryRequestSpan);
        return await PasskeyRecovery.RequestLink(
                viewModel.Email,
                RecoveryRequestLimiter.Permit,
                domainPostman.SendMessages,
                cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                _ => [RecoverRequestForm.SentFragment()],
                error => error.ToContent(),
                content => [RecoverRequestForm.ErrorFragment(viewModel, content.Message)]
            );
    }

    internal static async Task<RazorComponentResult> ConfirmRecovery(
        [FromForm] RecoverConfirmViewModel viewModel,
        ITableClientFactory tableClientFactory,
        IPasswordlessClient passwordlessClient,
        ILogger<RecoverPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.RecoveryConfirmSpan);
        return await PasskeyRecovery.Confirm(
                viewModel.Token,
                tableClientFactory.TableStorageRecoveryLinkGetter(),
                tableClientFactory.TableStorageRecoveryLinkConsumer(),
                tableClientFactory.TableStorageExistentUserGetterById(),
                passwordlessClient,
                DateTimeOffset.UtcNow,
                cancellationToken)
            .Map(result =>
            {
                viewModel.RegisterToken = result.Token.Token;
                return viewModel;
            })
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                model => [RecoverConfirmForm.SuccessFragment(model)],
                error => error.ToContent(),
                content => [RecoverConfirmForm.ErrorFragment(viewModel, content.Message)]
            );
    }

    // The CancellationToken keeps the signature off the (HttpContext) => Task RequestDelegate shape,
    // so it binds as a route handler whose IResult is written (ASP0016).
    internal static async Task<IResult> Logout(
        [FromQuery] string? returnUrl,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect(httpContext, LocalReturnUrl(returnUrl));
    }

    // Auth-state transitions full-reload (HX-Redirect) for htmx so the shell rebuilds with the
    // now-authenticated nav; a normal browser request gets a local redirect.
    private static IResult Redirect(HttpContext httpContext, string localPath)
    {
        if (!httpContext.IsHtmxRequest())
            return Results.LocalRedirect(localPath);

        httpContext.Response.HxRedirect(localPath);
        return Results.Ok();
    }

    // Guards against open redirects: only same-site absolute paths are honoured.
    private static string LocalReturnUrl(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//")
            ? returnUrl
            : "/";

    private static Result<ClaimsPrincipal, AuthError> TryToCreatePrincipal(StoredUser user)
    {
        return user switch
        {
            ValidStoredUser vu => CreatePrincipal(vu),
            NotAStoredUser => new AuthError.UserNotFound()
        };
    }

    private static ClaimsPrincipal CreatePrincipal(ValidStoredUser storedUser)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, storedUser.Email),
            new(ClaimTypes.Email, storedUser.Email),
            new(CustomClaimTypes.Sub, storedUser.UserId),
            new(ClaimTypes.Role, storedUser.Role)
        };

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    internal static async Task<RazorComponentResult> AddCredential([FromForm] AddCredentialsViewModel viewModel,
        ITableClientFactory tableClientFactory,
        IPasswordlessClient passwordlessClient,
        ILogger<AddCredentialPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.AddCredentialSpan);
        return await UserCredentialRegistration.TryAddCredential(
                viewModel.Id,
                tableClientFactory.TableStorageExistentUserGetterById(),
                passwordlessClient,
                cancellationToken)
            .Map(result =>
            {
                viewModel.Token = result.Token.Token;
                return viewModel;
            })
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                model => [AddCredentialForm.SuccessFragment(model)],
                error => error.ToContent(),
                content => [AddCredentialForm.ErrorFragment(viewModel, content.Message)]
            );
    }
}