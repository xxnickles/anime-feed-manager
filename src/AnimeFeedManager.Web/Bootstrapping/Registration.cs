using AnimeFeedManager.Shared.Types;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.WebUtilities;
using AnimeFeedManager.Web.Features.Security.Identity;
using Passwordless;

namespace AnimeFeedManager.Web.Bootstrapping;

internal static class Registration
{
    internal static void RegisterSecurityServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>();
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/login";
                options.LogoutPath = "/logout";
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                options.Cookie.MaxAge = options.ExpireTimeSpan;
                options.SlidingExpiration = true;
                options.Cookie.SameSite = SameSiteMode.Strict;

                options.Events = new CookieAuthenticationEvents
                {
                    // A session must name the passkey it signed in with (passkey removal guards on it);
                    // without one the session ends and the next protected request challenges.
                    OnValidatePrincipal = async ctx =>
                    {
                        var hasCredential = ctx.Principal?.GetSessionCredential().AsResult()
                            .MatchToValue(_ => true, _ => false) ?? false;
                        if (hasCredential)
                            return;

                        ctx.RejectPrincipal();
                        await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    },
                    OnRedirectToLogin = ctx =>
                    {
                        // Using custom feature to determine the request type
                        var requestType = ctx.HttpContext.Features.Get<HtmxRequestFeature>()?.RequestType ?? new Html();

                        switch (requestType)
                        {
                            // AJAX equivalent. Maybe we can still use the full redirection 
                            case Json:
                                ctx.Response.Headers.Location = ctx.RedirectUri;
                                ctx.Response.StatusCode = 401;
                                break;
                            // For non-boosted (partial) htmx requests, customize the redirect path
                            case Partial partialRequest:
                            {
                                var loginPath = QueryHelpers.AddQueryString(options.LoginPath,
                                    options.ReturnUrlParameter, partialRequest.CurrentPagePath);
                                ctx.Response.Redirect(loginPath);
                                break;
                            }
                            case Html or HxBoosted:
                                // Normal full-page navigation
                                ctx.Response.Redirect(ctx.RedirectUri);
                                break;
                        }


                        return Task.CompletedTask;
                    },
                    OnRedirectToAccessDenied = ctx =>
                    {
                        // Using custom feature to determine the request type
                        var requestType = ctx.HttpContext.Features.Get<HtmxRequestFeature>()?.RequestType ?? new Html();

                        switch (requestType)
                        {
                            // AJAX equivalent. Maybe we can still use the full redirection 
                            case Json:
                                ctx.Response.Headers.Location = ctx.RedirectUri;
                                ctx.Response.StatusCode = 403;
                                break;
                            // For non-boosted (partial) htmx requests, customize the redirect path
                            case Partial partialRequest:
                            {
                                var loginPath = QueryHelpers.AddQueryString(options.LoginPath,
                                    options.ReturnUrlParameter, partialRequest.CurrentPagePath);
                                ctx.Response.Redirect(loginPath);
                                break;
                            }
                            case Html or HxBoosted:
                                // Normal full-page navigation
                                ctx.Response.Redirect(ctx.RedirectUri);
                                break;
                        }

                        return Task.CompletedTask;
                    }
                };
            });


        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Policies.AdminRequired, policy => policy.RequireRole(UserRole.Admin()));

        builder.Services.AddPasskeyIdentity(builder.Configuration);

        const string passwordlessSection = "Passwordless";
        builder.Services.Configure<PasswordlessOptions>(builder.Configuration.GetSection(passwordlessSection));

        // Add Passwordless
        builder.Services.AddPasswordlessSdk(options =>
        {
            builder.Configuration.GetRequiredSection(passwordlessSection).Bind(options);
        });
    }
}