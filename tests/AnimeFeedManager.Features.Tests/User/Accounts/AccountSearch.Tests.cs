using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;
using static AnimeFeedManager.Features.Tests.Helpers.TestPasskeys;
using static AnimeFeedManager.Features.Tests.User.Accounts.AccountFakes;

namespace AnimeFeedManager.Features.Tests.User.Accounts;

public class AccountSearchTests
{
    [Fact]
    public async Task Should_Summarize_The_Account_With_Its_Passkey_Count_When_Email_Matches()
    {
        var result = await AccountSearch.ByEmail("someone@example.com", UserByEmail(AUser(UserRole.Admin())),
            Passkeys(Passkey(1), Passkey(2)).Get, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(lookup => Assert.Equal(
            new AccountSummary(UserId, UserEmail, UserRole.Admin(), 2),
            Assert.IsType<FoundAccount>(lookup).Account));
    }

    [Fact]
    public async Task Should_Return_NoAccount_Without_Listing_Passkeys_When_Email_Matches_Nobody()
    {
        var passkeys = Passkeys();

        var result = await AccountSearch.ByEmail("someone@example.com", UserByEmail(new NotAStoredUser()),
            passkeys.Get, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(lookup => Assert.IsType<NoAccount>(lookup));
        Assert.Equal(0, passkeys.Calls);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_Omitting_The_Input_When_Email_Is_Malformed()
    {
        var lookedUp = false;
        ExistentUserGetterByEmail getter = (_, _) =>
        {
            lookedUp = true;
            return Task.FromResult(Result<StoredUser, StorageError>.Success(new NotAStoredUser()));
        };

        var result = await AccountSearch.ByEmail("not-an-email", getter, Passkeys().Get,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error =>
        {
            var fields = Assert.IsType<ValidationError.Fields>(error.Value);
            Assert.DoesNotContain(fields.Errors.SelectMany(field => field.Errors),
                message => message.Contains("not-an-email"));
        });
        Assert.False(lookedUp);
    }

    [Fact]
    public async Task Should_Summarize_The_Account_When_Id_Matches()
    {
        var result = await AccountSearch.ById(UserId, UserById(AUser(UserRole.User())), Passkeys(Passkey(1)).Get,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(lookup => Assert.Equal(
            new AccountSummary(UserId, UserEmail, UserRole.User(), 1),
            Assert.IsType<FoundAccount>(lookup).Account));
    }

    [Fact]
    public async Task Should_Fail_When_Listing_Passkeys_Fails()
    {
        UserPasskeysGetter failing = (_, _) => Failed<ImmutableArray<StoredPasskey>>();

        var result = await AccountSearch.ById(UserId, UserById(AUser(UserRole.User())), failing,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
    }

    private static CountingPasskeys Passkeys(params StoredPasskey[] passkeys) => new(passkeys);

    private sealed class CountingPasskeys(StoredPasskey[] passkeys)
    {
        public int Calls { get; private set; }

        public Task<Result<ImmutableArray<StoredPasskey>, StorageError>> Get(NoEmptyString userId,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result<ImmutableArray<StoredPasskey>, StorageError>.Success([.. passkeys]));
        }
    }
}
