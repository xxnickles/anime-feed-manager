using System.Security.Claims;
using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.LoginProcess;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;
using AnimeFeedManager.Features.User.Recovery.Storage.Stores;
using AnimeFeedManager.Web.Features.Security.Identity;
using AnimeFeedManager.Web.Htmx.Static;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace AnimeFeedManager.Web.Features.Security.Endpoints;

internal static class SecurityHandlers
{
    internal const string CompleteSignInRoute = CeremonyCookie.Path + "/login";
    internal const string CompleteRegistrationRoute = CeremonyCookie.Path + "/register";
    internal const string CompleteRecoveryRoute = CeremonyCookie.Path + "/recover";

    private static readonly ActivitySource Source = new(Telemetry.WebSecuritySource);

    internal static async Task<RazorComponentResult> StartSignIn(
        [FromForm] LoginViewModel viewModel,
        HttpContext httpContext,
        ILogger<LoginPage> logger)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.PasskeyOptionsSpan);
        return await PasskeyCeremony.RequestOptions(httpContext)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                options =>
                [
                    PasskeyPrompt.AsRenderFragment(LoginForm.Id, options, PasskeyPrompt.Ceremony.Get,
                        CompleteSignInRoute, "Waiting for your passkey...",
                        new Dictionary<string, string> { [nameof(LoginViewModel.ReturnUrl)] = viewModel.ReturnUrl })
                ],
                error => error.ToContent(),
                content => [LoginForm.ErrorFragment(viewModel, content.Message)]);
    }

    internal static async Task<IResult> CompleteSignIn(
        [FromForm] LoginViewModel viewModel,
        HttpContext httpContext,
        ITableClientFactory tableClientFactory,
        ILogger<LoginPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.LoginSpan);
        return await PasskeyCeremony.Assert(httpContext, viewModel.Credential)
            .MapError(SignInError.Widen)
            .Bind(use => PasskeySignIn.Complete(
                use,
                DateTimeOffset.UtcNow,
                tableClientFactory.TableStorageExistentUserGetterById(),
                tableClientFactory.TableStoragePasskeyUseRecorder(),
                cancellationToken))
            .Map(CreatePrincipal)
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

    internal static async Task<RazorComponentResult> RequestRegistration(
        [FromForm] RegisterViewModel viewModel,
        IDomainPostman domainPostman,
        ILogger<RegisterPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.RegistrationRequestSpan);
        return await RegistrationLink.RequestLink(
                viewModel.Email,
                EmailRequestLimiter.Registration.Permit,
                domainPostman.SendMessages,
                cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                _ => [RegistrationForm.SentFragment()],
                error => error.ToContent(),
                content => [RegistrationForm.ErrorFragment(viewModel, content.Message)]);
    }

    internal static async Task<RazorComponentResult> StartRegistration(
        [FromForm] RegisterConfirmViewModel viewModel,
        HttpContext httpContext,
        ITableClientFactory tableClientFactory,
        ILogger<RegisterPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.PasskeyOptionsSpan);
        return await RegistrationLink.Inspect(
                viewModel.Token,
                tableClientFactory.TableStorageRegistrationLinkGetter(),
                DateTimeOffset.UtcNow,
                cancellationToken)
            .Bind(link => PasskeyCeremony.CreationOptions(httpContext, link.Registration.UserId,
                link.Registration.Email))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                options =>
                [
                    PasskeyPrompt.AsRenderFragment(RegisterConfirmForm.Id, options, PasskeyPrompt.Ceremony.Create,
                        CompleteRegistrationRoute, "Setting up your passkey...",
                        new Dictionary<string, string> { [nameof(RegisterConfirmViewModel.Token)] = viewModel.Token })
                ],
                error => error.ToContent(),
                content => [RegisterConfirmForm.ErrorFragment(viewModel, content.Message)]);
    }

    internal static async Task<RazorComponentResult> CompleteRegistration(
        [FromForm] RegisterConfirmViewModel viewModel,
        HttpContext httpContext,
        ITableClientFactory tableClientFactory,
        IDomainPostman domainPostman,
        ILogger<RegisterPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.RegisterSpan);
        return await PasskeyCeremony.Attest(httpContext, viewModel.Credential)
            .MapError(RegistrationError.Widen)
            .Bind(attested => RegistrationLink.Redeem(
                    viewModel.Token,
                    new NewRegistration(attested.Email, attested.UserId),
                    tableClientFactory.TableStorageRegistrationLinkGetter(),
                    tableClientFactory.TableStorageEmailLinkConsumer(),
                    DateTimeOffset.UtcNow,
                    cancellationToken)
                .Bind(registration => UserRegistration.Complete(
                    registration,
                    attested.Passkey,
                    tableClientFactory.TableStorageUserEmailIndexAdder(),
                    tableClientFactory.TableStorageUserEmailIndexReplacer(),
                    tableClientFactory.TableStorageExistentUserGetterByEmail(),
                    tableClientFactory.TableStoragePasskeyAdder(),
                    tableClientFactory.TableStorageUserUpdater(),
                    domainPostman.SendMessages,
                    cancellationToken)))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                _ => [RegisterConfirmForm.SuccessFragment()],
                error => error.ToContent(),
                content => [RegisterConfirmForm.ErrorFragment(viewModel, content.Message)]);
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
                EmailRequestLimiter.Recovery.Permit,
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

    internal static async Task<RazorComponentResult> StartRecovery(
        [FromForm] RecoverConfirmViewModel viewModel,
        HttpContext httpContext,
        ITableClientFactory tableClientFactory,
        ILogger<RecoverPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.PasskeyOptionsSpan);
        return await PasskeyRecovery.Enrollee(
                viewModel.Token,
                tableClientFactory.TableStorageRecoveryLinkGetter(),
                tableClientFactory.TableStorageExistentUserGetterById(),
                DateTimeOffset.UtcNow,
                cancellationToken)
            .Bind(user => PasskeyCeremony.CreationOptions(httpContext, user.UserId, user.Email))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                options =>
                [
                    PasskeyPrompt.AsRenderFragment(RecoverConfirmForm.Id, options, PasskeyPrompt.Ceremony.Create,
                        CompleteRecoveryRoute, "Setting up your passkey...",
                        new Dictionary<string, string> { [nameof(RecoverConfirmViewModel.Token)] = viewModel.Token })
                ],
                error => error.ToContent(),
                content => [RecoverConfirmForm.ErrorFragment(viewModel, content.Message)]);
    }

    internal static async Task<RazorComponentResult> CompleteRecovery(
        [FromForm] RecoverConfirmViewModel viewModel,
        HttpContext httpContext,
        ITableClientFactory tableClientFactory,
        IDomainPostman domainPostman,
        ILogger<RecoverPage> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(SecurityTelemetry.RecoveryConfirmSpan);
        return await PasskeyCeremony.Attest(httpContext, viewModel.Credential)
            .MapError(RecoveryLinkError.Widen)
            .Bind(attested => PasskeyRecovery.Confirm(
                viewModel.Token,
                attested.UserId,
                attested.Passkey,
                tableClientFactory.TableStorageRecoveryLinkGetter(),
                tableClientFactory.TableStorageEmailLinkConsumer(),
                tableClientFactory.TableStorageExistentUserGetterById(),
                tableClientFactory.TableStoragePasskeyAdder(),
                domainPostman.SendMessages,
                DateTimeOffset.UtcNow,
                cancellationToken))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                _ => [RecoverConfirmForm.SuccessFragment()],
                error => error.ToContent(),
                content => [RecoverConfirmForm.ErrorFragment(viewModel, content.Message)]);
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
    internal static IResult Redirect(HttpContext httpContext, string localPath)
    {
        if (!httpContext.IsHtmxRequest())
            return Results.LocalRedirect(localPath);

        httpContext.Response.HxRedirect(localPath);
        return Results.Ok();
    }

    // The htmx path writes this into HX-Redirect unchecked, so it must reject `//host` and `/\host` too.
    private static string LocalReturnUrl(string? returnUrl) =>
        RedirectHttpResult.IsLocalUrl(returnUrl) ? returnUrl! : "/";

    private static ClaimsPrincipal CreatePrincipal(SignedInUser signedIn)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, signedIn.User.Email),
            new(ClaimTypes.Email, signedIn.User.Email),
            new(CustomClaimTypes.Sub, signedIn.User.UserId),
            new(ClaimTypes.Role, signedIn.User.Role),
            new(CustomClaimTypes.CredentialId, signedIn.CredentialId.Encode())
        };

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}
