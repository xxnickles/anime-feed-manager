using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.SystemEvents;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Accounts.Storage.Stores;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using static AnimeFeedManager.Features.Tests.User.Accounts.AccountFakes;

namespace AnimeFeedManager.Features.Tests.User.Accounts;

public class AccountDeletionTests
{
    #region Delete Tests

    [Fact]
    public async Task Should_Queue_The_Purge_Before_Removing_The_User_Row_When_User_Is_Not_Admin()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Delete(UserId, UserById(AUser(UserRole.User())), log.Sender(),
            RowRemover(log), TestContext.Current.CancellationToken);

        result.AssertOnSuccess(user => Assert.Equal(UserId, user.UserId));
        Assert.Equal(["send", "remove-row"], log.Calls);
        var message = Assert.IsType<AccountDeleted>(Assert.Single(log.Sent));
        Assert.Equal(("user-1", "someone@example.com"), (message.UserId, message.Email));
    }

    [Fact]
    public async Task Should_Fail_With_AdminNotRemovable_And_Touch_Nothing_When_User_Is_Admin()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Delete(UserId, UserById(AUser(UserRole.Admin())), log.Sender(),
            RowRemover(log), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AccountError.AdminNotRemovable>(error.Value));
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Fail_With_AccountNotFound_And_Touch_Nothing_When_User_Is_Missing()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Delete(UserId, UserById(new NotAStoredUser()), log.Sender(),
            RowRemover(log), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AccountError.AccountNotFound>(error.Value));
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Keep_The_User_Row_When_Queueing_The_Purge_Fails()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Delete(UserId, UserById(AUser(UserRole.User())), log.Sender(delivers: false),
            RowRemover(log), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<DeliveryError.NoTargetBox>(error.Value));
        Assert.Equal(["send"], log.Calls);
    }

    #endregion

    #region Purge Tests

    [Fact]
    public async Task Should_Purge_User_Rows_Email_Claim_Subscriptions_And_Events_When_Message_Is_Valid()
    {
        var log = new CallLog();
        Email? releasedEmail = null;
        UserEmailIndexReleaser releaser = (email, _, _) =>
        {
            log.Record("release-email");
            releasedEmail = email;
            return Done();
        };

        var result = await AccountDeletion.Purge(new AccountDeleted("user-1", "someone@example.com"),
            Counting(log, "partition"), releaser, (_, _) => Count(log, "subscriptions"), (_, _) => Count(log, "events"),
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(account => Assert.Equal(new PurgedAccount(UserId, UserEmail), account));
        Assert.Equal(["partition", "release-email", "subscriptions", "events"], log.Calls);
        Assert.Equal(UserEmail, releasedEmail);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_Omitting_The_Input_And_Purge_Nothing_When_Email_Is_Malformed()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Purge(new AccountDeleted("user-1", "not-an-email"),
            Counting(log, "partition"), (_, _, _) => Done(), (_, _) => Count(log, "subscriptions"),
            (_, _) => Count(log, "events"), TestContext.Current.CancellationToken);

        result.AssertOnError(error =>
        {
            var fields = Assert.IsType<ValidationError.Fields>(error.Value);
            Assert.DoesNotContain(fields.Errors.SelectMany(field => field.Errors),
                message => message.Contains("not-an-email"));
        });
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_When_User_Id_Is_Empty()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Purge(new AccountDeleted(" ", "someone@example.com"),
            Counting(log, "partition"), (_, _, _) => Done(), (_, _) => Count(log, "subscriptions"),
            (_, _) => Count(log, "events"), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<ValidationError.Fields>(error.Value));
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Stop_At_The_First_Failed_Purge()
    {
        var log = new CallLog();

        var result = await AccountDeletion.Purge(new AccountDeleted("user-1", "someone@example.com"),
            Counting(log, "partition"), (_, _, _) => Done(),
            (_, _) =>
            {
                log.Record("subscriptions");
                return Failed<int>();
            },
            (_, _) => Count(log, "events"), TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
        Assert.Equal(["partition", "subscriptions"], log.Calls);
    }

    #endregion

    #region ReportToAdmins Tests

    [Fact]
    public async Task Should_Store_A_Completed_Admin_Event_With_The_User_Id_When_The_Purge_Succeeds()
    {
        var log = new CallLog();

        var result = await Purged().ReportToAdmins("user-1", _ => false, log.Sender(),
            TestContext.Current.CancellationToken);

        result.AssertSuccess();
        var notice = Assert.IsType<SystemEvent>(Assert.Single(log.Sent));
        Assert.Equal((EventTarget.LocalStorage, EventType.Completed, nameof(AccountPurged)),
            (notice.Target, notice.Type, notice.Payload.PayloadTypeName));
        Assert.Equal(TargetConsumer.Admin(), notice.Consumer);
        Assert.Contains("user-1", notice.Payload.Payload);
        Assert.DoesNotContain("someone@example.com", notice.Payload.Payload);
    }

    [Fact]
    public async Task Should_Store_A_Toasted_Failure_Event_When_The_Purge_Fails_Without_Retry()
    {
        var log = new CallLog();

        var result = await FailedPurge().ReportToAdmins("user-1", _ => false, log.Sender(),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error));
        var notice = Assert.IsType<SystemEvent>(Assert.Single(log.Sent));
        Assert.Equal((EventTarget.Both, EventType.Error, nameof(AccountPurgeFailed)),
            (notice.Target, notice.Type, notice.Payload.PayloadTypeName));
    }

    [Fact]
    public async Task Should_Store_Nothing_When_The_Failure_Will_Be_Retried()
    {
        var log = new CallLog();

        var result = await FailedPurge().ReportToAdmins("user-1", _ => true, log.Sender(),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error));
        Assert.Empty(log.Calls);
    }

    [Fact]
    public async Task Should_Stay_Successful_When_Storing_The_Completed_Event_Fails()
    {
        var log = new CallLog();

        var result = await Purged().ReportToAdmins("user-1", _ => false, log.Sender(delivers: false),
            TestContext.Current.CancellationToken);

        result.AssertSuccess();
        Assert.Equal(["send"], log.Calls);
    }

    #endregion

    #region Test Helpers

    private static Task<Result<PurgedAccount, StorageError>> Purged() =>
        Task.FromResult(Result<PurgedAccount, StorageError>.Success(new PurgedAccount(UserId, UserEmail)));

    private static Task<Result<PurgedAccount, StorageError>> FailedPurge() => Failed<PurgedAccount>();

    private static UserRowRemover RowRemover(CallLog log) => (_, _) =>
    {
        log.Record("remove-row");
        return Done();
    };

    private static UserPartitionPurger Counting(CallLog log, string name) => (_, _) => Count(log, name);

    private static Task<Result<int, StorageError>> Count(CallLog log, string name)
    {
        log.Record(name);
        return Task.FromResult(Result<int, StorageError>.Success(1));
    }

    #endregion
}
