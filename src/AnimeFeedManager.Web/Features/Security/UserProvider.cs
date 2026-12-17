using System.Security.Claims;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Web.Features.Security;

internal static class CustomClaimTypes
{
    internal const string Sub = "sub";

    /// <summary>Base64url id of the passkey the session signed in with.</summary>
    internal const string CredentialId = "credential_id";
}

internal static class UserProvider
{
    internal static AppUser GetCurrentUser(this HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated is null or false)
            return new Anonymous();

        var userId = context.User.FindFirstValue(CustomClaimTypes.Sub);
        var email = context.User.FindFirstValue(ClaimTypes.Email);
        var role = UserRole.FromString(context.User.FindFirstValue(ClaimTypes.Role) ??
                                       string.Empty);

        return (userId, email, role.IsAdmin()) switch
        {
            (not null, not null, true) => GetAdmin(userId, email),
            (not null, not null, false) => GetAppUser(userId, email),
            _ => new Anonymous()
        };
    }

    internal static Validation<CredentialId> GetSessionCredential(this ClaimsPrincipal user) =>
        CredentialId.Parse(user.FindFirstValue(CustomClaimTypes.CredentialId) ?? string.Empty);

    private static AppUser GetAppUser(string userId, string email)
    {
        return email.ParseAsEmail()
            .And(userId.ParseAsNonEmpty())
            .AsResult()
            .MatchToValue(AppUser (r) => new RegularUser(
                    r.Item1,
                    r.Item2),
                _ => new Anonymous());
    }

    private static AppUser GetAdmin(string userId, string email)
    {
        return email.ParseAsEmail()
            .And(userId.ParseAsNonEmpty())
            .AsResult()
            .MatchToValue(AppUser (r) => new AdminUser(
                    r.Item1,
                    r.Item2),
                _ => new Anonymous());
    }
}