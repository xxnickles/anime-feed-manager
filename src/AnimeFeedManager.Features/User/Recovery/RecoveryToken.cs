using System.Buffers.Text;
using System.Security.Cryptography;

namespace AnimeFeedManager.Features.User.Recovery;

/// <summary>Secret carried by a recovery link; only its <see cref="Hash"/> is persisted.</summary>
public sealed class RecoveryToken
{
    private const int ByteLength = 32;

    private readonly byte[] _bytes;

    private RecoveryToken(byte[] bytes) => _bytes = bytes;

    public static RecoveryToken New() => new(RandomNumberGenerator.GetBytes(ByteLength));

    public static Validation<RecoveryToken> Parse(string value) =>
        Base64Url.IsValid(value, out var decodedLength) && decodedLength == ByteLength
            ? Validation<RecoveryToken>.Valid(new RecoveryToken(Base64Url.DecodeFromChars(value)))
            : Validation<RecoveryToken>.Invalid(new FieldError("Token", ["Not a recovery token"]));

    public RecoveryTokenHash Hash => new(Convert.ToHexStringLower(SHA256.HashData(_bytes)));

    // Deliberately not ToString: the raw token must not end up in logs by accident.
    public string Encode() => Base64Url.EncodeToString(_bytes);
}

/// <summary>Lowercase hex SHA-256 of a <see cref="RecoveryToken"/>; safe as a table row key.</summary>
public sealed record RecoveryTokenHash(string Value)
{
    public static implicit operator string(RecoveryTokenHash hash) => hash.Value;
}
