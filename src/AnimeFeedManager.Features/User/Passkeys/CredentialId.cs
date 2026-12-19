using System.Buffers.Text;

namespace AnimeFeedManager.Features.User.Passkeys;

/// <summary>A passkey credential id; travels as base64url (claims, forms) and compares by bytes.</summary>
public sealed class CredentialId : IEquatable<CredentialId>
{
    private readonly byte[] _bytes;

    private CredentialId(byte[] bytes) => _bytes = bytes;

    internal byte[] Bytes => _bytes;

    public static CredentialId FromBytes(byte[] bytes) => new([.. bytes]);

    public static Validation<CredentialId> Parse(string value) =>
        Base64Url.IsValid(value, out var decodedLength) && decodedLength > 0
            ? Validation<CredentialId>.Valid(new CredentialId(Base64Url.DecodeFromChars(value)))
            : Validation<CredentialId>.Invalid(new FieldError("CredentialIds", ["Not a passkey id"]));

    public byte[] ToBytes() => [.. _bytes];

    public string Encode() => Base64Url.EncodeToString(_bytes);

    public bool Equals(CredentialId? other) => other is not null && _bytes.AsSpan().SequenceEqual(other._bytes);

    public override bool Equals(object? obj) => Equals(obj as CredentialId);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(_bytes);
        return hash.ToHashCode();
    }

    public override string ToString() => Encode();
}
