using AnimeFeedManager.Features.User.Passkeys;
using Microsoft.AspNetCore.Identity;

namespace AnimeFeedManager.Web.Features.Security.Identity;

internal static class PasskeyMapping
{
    internal static UserPasskeyInfo ToInfo(this StoredPasskey passkey) =>
        new(passkey.Id.ToBytes(), passkey.PublicKey, passkey.CreatedAt, passkey.SignCount, [.. passkey.Transports],
            passkey.IsUserVerified, passkey.IsBackupEligible, passkey.IsBackedUp, passkey.AttestationObject,
            passkey.ClientDataJson)
        {
            Name = passkey.Name,
            Aaguid = passkey.Aaguid
        };

    internal static StoredPasskey ToStoredPasskey(this UserPasskeyInfo info) =>
        new(CredentialId.FromBytes(info.CredentialId), info.PublicKey, info.SignCount, [.. info.Transports ?? []],
            info.IsUserVerified, info.IsBackupEligible, info.IsBackedUp, info.Aaguid ?? [], info.AttestationObject,
            info.ClientDataJson, UserPasskeys.DefaultName(info.CreatedAt), info.CreatedAt, null);
}
