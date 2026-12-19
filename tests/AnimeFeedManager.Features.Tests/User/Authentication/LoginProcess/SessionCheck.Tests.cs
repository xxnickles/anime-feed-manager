using AnimeFeedManager.Features.User.Authentication.LoginProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using static AnimeFeedManager.Features.Tests.Helpers.TestPasskeys;

namespace AnimeFeedManager.Features.Tests.User.Authentication.LoginProcess;

public class SessionCheckTests
{
    private static readonly NoEmptyString UserId = NoEmptyString.FromString("user-1");
    private static readonly SessionClaims Session = new(UserId, Id(1), UserRole.User());

    [Fact]
    public async Task Should_Be_Current_When_User_Role_And_Passkey_Match()
    {
        var result = await SessionCheck.Run(Session, UserById(AUser(UserRole.User())), PasskeyLookup(new FoundPasskey(Passkey(1))),
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(status => Assert.IsType<SessionCurrent>(status));
    }

    [Fact]
    public async Task Should_Revoke_When_User_Was_Removed()
    {
        var passkeys = new CountingPasskeyGetter(new FoundPasskey(Passkey(1)));

        var result = await SessionCheck.Run(Session, UserById(new NotAStoredUser()), passkeys.Get,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(status => Assert.Equal("user removed", Assert.IsType<SessionRevoked>(status).Reason));
        Assert.Equal(0, passkeys.Calls);
    }

    [Fact]
    public async Task Should_Revoke_When_Role_Changed()
    {
        var result = await SessionCheck.Run(Session, UserById(AUser(UserRole.Admin())), PasskeyLookup(new FoundPasskey(Passkey(1))),
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(status => Assert.Equal("role changed", Assert.IsType<SessionRevoked>(status).Reason));
    }

    [Fact]
    public async Task Should_Revoke_When_Session_Passkey_Was_Removed()
    {
        var result = await SessionCheck.Run(Session, UserById(AUser(UserRole.User())), PasskeyLookup(new NoPasskey()),
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(status => Assert.Equal("passkey removed", Assert.IsType<SessionRevoked>(status).Reason));
    }

    [Fact]
    public async Task Should_Fail_When_User_Lookup_Fails()
    {
        ExistentUserGetterById failing = (_, _) =>
            Task.FromResult(Result<StoredUser, StorageError>.Failure(new StorageError.NotFound(typeof(object))));

        var result = await SessionCheck.Run(Session, failing, PasskeyLookup(new FoundPasskey(Passkey(1))),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.NotFound>(error));
    }

    private static ValidStoredUser AUser(UserRole role) => new(Email.FromString("someone@example.com"), UserId, role);

    private static ExistentUserGetterById UserById(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    private static UserPasskeyGetter PasskeyLookup(PasskeyLookup lookup) =>
        (_, _, _) => Task.FromResult(Result<PasskeyLookup, StorageError>.Success(lookup));

    private sealed class CountingPasskeyGetter(PasskeyLookup lookup)
    {
        public int Calls { get; private set; }

        public Task<Result<PasskeyLookup, StorageError>> Get(NoEmptyString userId, CredentialId id,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result<PasskeyLookup, StorageError>.Success(lookup));
        }
    }
}
