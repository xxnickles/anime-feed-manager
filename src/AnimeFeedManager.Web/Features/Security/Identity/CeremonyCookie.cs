using System.Security.Cryptography;
using AnimeFeedManager.Features.User.Authentication;
using Microsoft.AspNetCore.DataProtection;

namespace AnimeFeedManager.Web.Features.Security.Identity;

internal enum CeremonyPurpose
{
    Attestation,
    Assertion
}

/// <summary>Keeps the handler's ceremony state between issuing options and verifying the browser's response.</summary>
internal static class CeremonyCookie
{
    /// <summary>Endpoints that verify a ceremony must live under this path to receive the cookie.</summary>
    internal const string Path = "/passkey";

    private const string Name = "afm.passkey";

    internal static void Write(HttpContext context, CeremonyPurpose purpose, string state, TimeSpan lifetime)
    {
        var protector = Protector(context, purpose);
        context.Response.Cookies.Append(Name, protector.Protect(state, lifetime), new CookieOptions
        {
            Path = Path,
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            MaxAge = lifetime
        });
    }

    /// <summary>Reads and clears the state; fails with <see cref="AuthError.PasskeyCeremonyExpired"/> when missing, expired or tampered with.</summary>
    internal static Result<string, AuthError> Take(HttpContext context, CeremonyPurpose purpose)
    {
        context.Response.Cookies.Delete(Name, new CookieOptions { Path = Path, Secure = true });
        if (context.Request.Cookies[Name] is not { Length: > 0 } protectedState)
            return new AuthError.PasskeyCeremonyExpired();

        try
        {
            return Protector(context, purpose).Unprotect(protectedState);
        }
        catch (CryptographicException)
        {
            return new AuthError.PasskeyCeremonyExpired();
        }
    }

    private static ITimeLimitedDataProtector Protector(HttpContext context, CeremonyPurpose purpose) =>
        context.RequestServices.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector($"AnimeFeedManager.PasskeyCeremony.{purpose}")
            .ToTimeLimitedDataProtector();
}
