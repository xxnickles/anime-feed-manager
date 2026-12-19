using System.Globalization;
using System.Security.Claims;
using AnimeFeedManager.Features.User.Authentication.LoginProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using AnimeFeedManager.Shared.Types;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace AnimeFeedManager.Web.Features.Security;

/// <summary>Cookie validation: rechecks the session against storage at most once per <see cref="Interval"/>.</summary>
internal static class SessionValidation
{
    // Bounds how long a removed passkey or user, or a changed role, keeps a live session.
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    // In the ticket, not IssuedUtc: sliding renewal resets IssuedUtc, which would postpone the check indefinitely.
    private const string CheckedAtKey = "afm.session.checked";

    internal static Task Validate(CookieValidatePrincipalContext context)
    {
        var now = DateTimeOffset.UtcNow;
        return (context.Principal ?? new ClaimsPrincipal()).GetSessionClaims()
            .AsResult()
            .MatchToValue(
                claims => IsDue(context.Properties, now) ? Check(context, claims, now) : Task.CompletedTask,
                _ => Revoke(context));
    }

    // A storage failure keeps the session and retries on the next request; it's logged, not treated as revocation.
    private static Task Check(CookieValidatePrincipalContext context, SessionClaims claims, DateTimeOffset now)
    {
        var services = context.HttpContext.RequestServices;
        var tableClientFactory = services.GetRequiredService<ITableClientFactory>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SessionValidation));
        return SessionCheck.Run(
                claims,
                tableClientFactory.TableStorageExistentUserGetterById(),
                tableClientFactory.TableStorageUserPasskeyGetter(),
                context.HttpContext.RequestAborted)
            .Tap(status => Apply(context, status, now))
            .FlushLogs(logger);
    }

    private static Task Apply(CookieValidatePrincipalContext context, SessionStatus status, DateTimeOffset now) =>
        status switch
        {
            SessionCurrent => MarkChecked(context, now),
            SessionRevoked => Revoke(context)
        };

    private static Task MarkChecked(CookieValidatePrincipalContext context, DateTimeOffset now)
    {
        context.Properties.Items[CheckedAtKey] = now.ToString("O", CultureInfo.InvariantCulture);
        context.ShouldRenew = true;
        return Task.CompletedTask;
    }

    private static bool IsDue(AuthenticationProperties properties, DateTimeOffset now) =>
        !properties.Items.TryGetValue(CheckedAtKey, out var checkedAt)
        || !DateTimeOffset.TryParse(checkedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var last)
        || now - last >= Interval;

    private static Task Revoke(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        return context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private static Validation<SessionClaims> GetSessionClaims(this ClaimsPrincipal principal) =>
        (principal.FindFirstValue(CustomClaimTypes.Sub) ?? string.Empty).ParseAsNonEmpty()
            .And(principal.GetSessionCredential())
            .Map(parsed => new SessionClaims(parsed.Item1, parsed.Item2,
                UserRole.FromString(principal.FindFirstValue(ClaimTypes.Role) ?? string.Empty)));
}
