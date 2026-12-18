namespace AnimeFeedManager.Features.User.Passkeys;

/// <summary>A registered passkey: what verifying its sign-ins needs, plus its name and usage dates.</summary>
public sealed record StoredPasskey(
    CredentialId Id,
    byte[] PublicKey,
    uint SignCount,
    ImmutableArray<string> Transports,
    bool IsUserVerified,
    bool IsBackupEligible,
    bool IsBackedUp,
    byte[] Aaguid,
    byte[] AttestationObject,
    byte[] ClientDataJson,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt);
