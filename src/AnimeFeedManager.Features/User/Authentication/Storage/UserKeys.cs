using System.Security.Cryptography;
using System.Text;

namespace AnimeFeedManager.Features.User.Authentication.Storage;

/// <summary>Users table keys; the user migration script builds its keys from these too.</summary>
public static class UserKeys
{
    public const string UserRow = "user";
    public const string EmailIndexRow = "index";

    // Hashed: emails may contain '/', '#' and '?', which table keys forbid.
    public static string EmailPartition(string email) =>
        $"email-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeEmail(email))))}";

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
