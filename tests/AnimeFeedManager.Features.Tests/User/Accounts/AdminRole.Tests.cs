using AnimeFeedManager.Features.SystemEvents;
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
        var message = Assert.IsType<AdminRoleGranted>(Assert.Single(log.Sent));
        Assert.Equal(("user-1", "someone@example.com"), (message.UserId, message.Email));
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

    [Fact]
    public void Should_Parse_The_Grant_When_Message_Is_Valid()
    {
        var result = AdminRole.ParseGrant(new AdminRoleGranted("user-1", "someone@example.com")).AsResult();

        result.AssertOnSuccess(admin => Assert.Equal(new GrantedAdmin(UserId, UserEmail), admin));
    }

    [Fact]
    public void Should_Fail_With_ValidationError_Omitting_The_Input_When_Grant_Email_Is_Malformed()
    {
        var result = AdminRole.ParseGrant(new AdminRoleGranted("user-1", "not-an-email")).AsResult();

        result.AssertOnError(fields => Assert.DoesNotContain(fields.Errors.SelectMany(field => field.Errors),
            message => message.Contains("not-an-email")));
    }

    [Fact]
    public async Task Should_Store_A_Completed_Admin_Event_When_The_Grant_Notice_Was_Sent()
    {
        var log = new CallLog();
        var notice = Task.FromResult(Result<GrantedAdmin, StorageError>.Success(new GrantedAdmin(UserId, UserEmail)));

        var result = await notice.ReportToAdmins("user-1", log.Sender(), TestContext.Current.CancellationToken);

        result.AssertSuccess();
        var stored = Assert.IsType<SystemEvent>(Assert.Single(log.Sent));
        Assert.Equal((EventTarget.LocalStorage, EventType.Completed, nameof(AdminRoleGrantNotified)),
            (stored.Target, stored.Type, stored.Payload.PayloadTypeName));
        Assert.DoesNotContain("someone@example.com", stored.Payload.Payload);
    }

    [Fact]
    public async Task Should_Store_A_Toasted_Failure_Event_When_The_Grant_Notice_Failed()
    {
        var log = new CallLog();

        var result = await Failed<GrantedAdmin>().ReportToAdmins("user-1", log.Sender(),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error));
        var stored = Assert.IsType<SystemEvent>(Assert.Single(log.Sent));
        Assert.Equal((EventTarget.Both, EventType.Error, nameof(AdminRoleGrantNoticeFailed)),
            (stored.Target, stored.Type, stored.Payload.PayloadTypeName));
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
