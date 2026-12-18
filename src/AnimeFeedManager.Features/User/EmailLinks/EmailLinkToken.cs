using System.Buffers.Text;
using System.Security.Cryptography;

namespace AnimeFeedManager.Features.User.EmailLinks;

/// <summary>Secret carried by an emailed link; only its <see cref="Hash"/> is persisted.</summary>
public sealed class EmailLinkToken
{
    private const int ByteLength = 32;

    private readonly byte[] _bytes;

    private EmailLinkToken(byte[] bytes) => _bytes = bytes;

    public static EmailLinkToken New() => new(RandomNumberGenerator.GetBytes(ByteLength));

    public static Validation<EmailLinkToken> Parse(string value) =>
        Base64Url.IsValid(value, out var decodedLength) && decodedLength == ByteLength
            ? Validation<EmailLinkToken>.Valid(new EmailLinkToken(Base64Url.DecodeFromChars(value)))
            : Validation<EmailLinkToken>.Invalid(new FieldError("Token", ["Not a link token"]));

    public EmailLinkTokenHash Hash => new(Convert.ToHexStringLower(SHA256.HashData(_bytes)));

    // Deliberately not ToString: the raw token must not end up in logs by accident.
    public string Encode() => Base64Url.EncodeToString(_bytes);
}

/// <summary>Lowercase hex SHA-256 of an <see cref="EmailLinkToken"/>; safe as a table row key.</summary>
public sealed record EmailLinkTokenHash(string Value)
{
    public static implicit operator string(EmailLinkTokenHash hash) => hash.Value;
}
