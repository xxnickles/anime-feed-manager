using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using AnimeFeedManager.Shared.Types;
using Microsoft.AspNetCore.Identity;

namespace AnimeFeedManager.Web.Features.Security.Identity;

/// <summary>
/// The reads <see cref="PasskeyHandler{TUser}"/> makes. Writes go through the Features processes, so the write
/// members throw. A storage failure throws too, so an outage isn't reported as a rejected passkey.
/// </summary>
internal sealed class PasskeyUserStore(ITableClientFactory tableClientFactory) : IUserPasskeyStore<PasskeyUser>
{
    private readonly ExistentUserGetterById _userGetter = tableClientFactory.TableStorageExistentUserGetterById();
    private readonly UserPasskeysGetter _passkeysGetter = tableClientFactory.TableStorageUserPasskeysGetter();
    private readonly UserPasskeyGetter _passkeyGetter = tableClientFactory.TableStorageUserPasskeyGetter();
    private readonly PasskeyOwnerGetter _ownerGetter = tableClientFactory.TableStoragePasskeyOwnerGetter();

    public Task<string> GetUserIdAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string>(user.Id);

    public Task<string?> GetUserNameAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Email);

    public Task<PasskeyUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(userId)
            ? Task.FromResult<PasskeyUser?>(null)
            : FindUser(NoEmptyString.FromString(userId), cancellationToken);

    public Task<IList<UserPasskeyInfo>> GetPasskeysAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        _passkeysGetter(user.Id, cancellationToken)
            .MatchToValue(IList<UserPasskeyInfo> (passkeys) => [.. passkeys.Select(p => p.ToInfo())], Fail<IList<UserPasskeyInfo>>);

    public Task<UserPasskeyInfo?> FindPasskeyAsync(PasskeyUser user, byte[] credentialId,
        CancellationToken cancellationToken) =>
        _passkeyGetter(user.Id, CredentialId.FromBytes(credentialId), cancellationToken)
            .MatchToValue(lookup => lookup switch
            {
                FoundPasskey found => found.Passkey.ToInfo(),
                NoPasskey => null
            }, Fail<UserPasskeyInfo?>);

    public Task<PasskeyUser?> FindByPasskeyIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        _ownerGetter(CredentialId.FromBytes(credentialId), cancellationToken)
            .MatchToValue(lookup => lookup switch
            {
                FoundPasskeyOwner owner => FindUser(owner.UserId, cancellationToken),
                NoPasskeyOwner => Task.FromResult<PasskeyUser?>(null)
            }, Fail<Task<PasskeyUser?>>)
            .Unwrap();

    private Task<PasskeyUser?> FindUser(NoEmptyString userId, CancellationToken cancellationToken) =>
        _userGetter(userId, cancellationToken)
            .MatchToValue(user => user switch
            {
                ValidStoredUser valid => new PasskeyUser(valid.UserId, valid.Email),
                NotAStoredUser => null
            }, Fail<PasskeyUser?>);

    private static T Fail<T>(StorageError error) => throw new InvalidOperationException(error.Message);

    public Task SetUserNameAsync(PasskeyUser user, string? userName, CancellationToken cancellationToken) =>
        throw NotSupported();

    public Task<string?> GetNormalizedUserNameAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        throw NotSupported();

    public Task SetNormalizedUserNameAsync(PasskeyUser user, string? normalizedName,
        CancellationToken cancellationToken) => throw NotSupported();

    public Task<IdentityResult> CreateAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        throw NotSupported();

    public Task<IdentityResult> UpdateAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        throw NotSupported();

    public Task<IdentityResult> DeleteAsync(PasskeyUser user, CancellationToken cancellationToken) =>
        throw NotSupported();

    public Task<PasskeyUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        throw NotSupported();

    public Task AddOrUpdatePasskeyAsync(PasskeyUser user, UserPasskeyInfo passkey,
        CancellationToken cancellationToken) => throw NotSupported();

    public Task RemovePasskeyAsync(PasskeyUser user, byte[] credentialId, CancellationToken cancellationToken) =>
        throw NotSupported();

    private static NotSupportedException NotSupported() =>
        new("The passkey handler only reads; user and passkey writes go through the Features processes.");

    public void Dispose()
    {
    }
}
