using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using static AnimeFeedManager.Features.Tests.User.Accounts.AccountFakes;

namespace AnimeFeedManager.Features.Tests.User.Accounts;

public class AdminRoleTests
{
    private static readonly NoEmptyString ActorId = NoEmptyString.FromString("admin-1");

    [Fact]
    public async Task Should_Write_Admin_And_Queue_The_Grant_Email_When_Granting_To_A_User()
    {
        var log = new CallLog();
        var updater = new RecordingUpdater(log);

        var result = await AdminRole.Change(ActorId, UserId, UserRole.Admin(), UserById(AUser(UserRole.User())),
            updater.Update, log.Sender(), TestContext.Current.CancellationToken);

        result.AssertOnSuccess(user => Assert.Equal(UserRole.Admin(), user.Role));
        Assert.Equal(["update", "send"], log.Calls);
        Assert.Equal(UserRole.Admin(), updater.Role);
        Assert.Equal("someone@example.com", Assert.IsType<AdminRoleGranted>(Assert.Single(log.Sent)).Email);
    }

    [Fact]
    public async Task Should_Write_User_And_Queue_Nothing_When_Revoking_From_An_Admin()
    {
        var log = new CallLog();
        var updater = new RecordingUpdater(log);

        var result = await AdminRole.Change(ActorId, UserId, UserRole.User(), UserById(AUser(UserRole.Admin())),
            updater.Update, log.Sender(), TestContext.Current.CancellationToken);

        result.AssertOnSuccess(user => Assert.Equal(UserRole.User(), user.Role));
        Assert.Equal(["update"], log.Calls);
        Assert.Equal(UserRole.User(), updater.Role);
    }

    [Fact]
    public async Task Should_Write_And_Queue_Nothing_When_Role_Is_Unchanged()
    {
        var log = new CallLog();

        var result = await AdminRole.Change(ActorId, UserId, UserRole.Admin(), UserById(AUser(UserRole.Admin())),
            new RecordingUpdater(log).Update, log.Sender(), TestContext.Current.CancellationToken);

        result.AssertOnSuccess(user => Assert.Equal(UserRole.Admin(), user.Role));
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Fail_With_OwnRoleUnchangeable_Without_Lookup_When_Target_Is_The_Actor()
    {
        var log = new CallLog();
        var lookedUp = false;
        ExistentUserGetterById getter = (_, _) =>
        {
            lookedUp = true;
            return Task.FromResult(Result<StoredUser, StorageError>.Success(AUser(UserRole.Admin())));
        };

        var result = await AdminRole.Change(ActorId, ActorId, UserRole.User(), getter,
            new RecordingUpdater(log).Update, log.Sender(), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AccountError.OwnRoleUnchangeable>(error.Value));
        Assert.False(lookedUp);
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Fail_With_AccountNotFound_When_Target_Is_Missing()
    {
        var log = new CallLog();

        var result = await AdminRole.Change(ActorId, UserId, UserRole.Admin(), UserById(new NotAStoredUser()),
            new RecordingUpdater(log).Update, log.Sender(), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AccountError.AccountNotFound>(error.Value));
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Queue_Nothing_When_Writing_The_Grant_Fails()
    {
        var log = new CallLog();
        UserUpdater failing = (_, _, _, _) =>
        {
            log.Record("update");
            return Failed<Unit>();
        };

        var result = await AdminRole.Change(ActorId, UserId, UserRole.Admin(), UserById(AUser(UserRole.User())),
            failing, log.Sender(), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
        Assert.Equal(["update"], log.Calls);
    }

    private sealed class RecordingUpdater(CallLog log)
    {
        public UserRole? Role { get; private set; }

        public Task<Result<Unit, StorageError>> Update(Email email, string userId, UserRole role,
            CancellationToken cancellationToken)
        {
            log.Record("update");
            Role = role;
            return Done();
        }
    }
}
