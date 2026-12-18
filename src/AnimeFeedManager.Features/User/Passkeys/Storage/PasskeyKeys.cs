using System.Security.Cryptography;

namespace AnimeFeedManager.Features.User.Passkeys.Storage;

/// <summary>Users table keys for passkeys: rows live in the owner's partition, the index in its own.</summary>
public static class PasskeyKeys
{
    public const string RowPrefix = "passkey-";
    public const string IndexRow = "index";

    // Next character after '-': upper bound of a RowKey prefix range.
    internal const string RowPrefixEnd = "passkey.";

    // Hashed: credential ids may run to 1023 bytes, past the 1 KiB key limit once encoded.
    public static string Row(CredentialId id) => $"{RowPrefix}{Convert.ToHexStringLower(SHA256.HashData(id.Bytes))}";

    public static string IndexPartition(CredentialId id) => Row(id);
}
