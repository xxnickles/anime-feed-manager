using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Features.User.Recovery.Events;
using AnimeFeedManager.Features.User.Recovery.Storage.Stores;
using Azure;
using Passwordless;
using Passwordless.Models;

namespace AnimeFeedManager.Features.Tests.User.Recovery;

public class PasskeyRecoveryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    private static readonly ETag LinkETag = new("W/\"etag-1\"");

    #region RequestLink Tests

    [Fact]
    public async Task Should_Queue_Request_When_Email_Is_Valid_And_Permitted()
    {
        var sender = new RecordingSender();

        var result = await PasskeyRecovery.RequestLink("someone@example.com", _ => true, sender.Send,
            TestContext.Current.CancellationToken);

        result.AssertSuccess();
        var request = Assert.IsType<PasskeyRecoveryRequested>(Assert.Single(sender.Sent));
        Assert.Equal("someone@example.com", request.Email);
    }

    [Fact]
    public async Task Should_Fail_With_RecoveryRateLimited_And_Queue_Nothing_When_Not_Permitted()
    {
        var sender = new RecordingSender();

        var result = await PasskeyRecovery.RequestLink("someone@example.com", _ => false, sender.Send,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RecoveryRateLimited>(error.Value));
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_Omitting_The_Input_And_Skip_Permit_When_Email_Is_Malformed()
    {
        var sender = new RecordingSender();
        var permitAsked = false;

        var result = await PasskeyRecovery.RequestLink("not-an-email", _ => permitAsked = true, sender.Send,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error =>
        {
            var fields = Assert.IsType<ValidationError.Fields>(error.Value);
            Assert.DoesNotContain(fields.Errors.SelectMany(field => field.Errors),
                message => message.Contains("not-an-email"));
        });
        Assert.False(permitAsked);
        Assert.Empty(sender.Sent);
    }

    #endregion

    #region IssueLink Tests

    [Fact]
    public async Task Should_Fail_With_Warning_And_Save_Nothing_When_No_Account_Matches()
    {
        var saver = new RecordingSaver();

        var result = await PasskeyRecovery.IssueLink("someone@example.com", UserByEmail(new NotAStoredUser()),
            saver.Save, Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<Warning>(error.Value));
        Assert.Null(saver.Saved);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_Omitting_The_Input_When_Email_Is_Malformed()
    {
        var saver = new RecordingSaver();

        var result = await PasskeyRecovery.IssueLink("not-an-email", UserByEmail(AUser), saver.Save, Now,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error =>
        {
            var fields = Assert.IsType<ValidationError.Fields>(error.Value);
            Assert.DoesNotContain(fields.Errors.SelectMany(field => field.Errors),
                message => message.Contains("not-an-email"));
        });
        Assert.Null(saver.Saved);
    }

    [Fact]
    public async Task Should_Save_Hash_Of_Returned_Token_When_Account_Exists()
    {
        var saver = new RecordingSaver();

        var result = await PasskeyRecovery.IssueLink("someone@example.com", UserByEmail(AUser), saver.Save, Now,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(issued =>
        {
            Assert.NotNull(saver.Saved);
            Assert.Equal(issued.Token.Hash, saver.Saved.Value.Hash);
            Assert.Equal("user-1", saver.Saved.Value.UserId.ToString());
            Assert.Equal(Now + PasskeyRecovery.LinkLifetime, saver.Saved.Value.ExpiresAt);
            Assert.Equal(saver.Saved.Value.ExpiresAt, issued.ExpiresAt);
        });
    }

    #endregion

    #region Inspect Tests

    [Fact]
    public async Task Should_Report_Invalid_When_Token_Cannot_Be_Parsed()
    {
        var result = await PasskeyRecovery.Inspect("garbage", LinkGetter(new NoRecoveryLink()), Now,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RecoveryLinkInvalid>(error.Value));
    }

    [Fact]
    public async Task Should_Report_Invalid_When_No_Link_Is_Stored()
    {
        var result = await PasskeyRecovery.Inspect(RecoveryToken.New().Encode(), LinkGetter(new NoRecoveryLink()),
            Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RecoveryLinkInvalid>(error.Value));
    }

    [Fact]
    public async Task Should_Report_Expired_When_Link_Expires_At_The_Current_Time()
    {
        var result = await PasskeyRecovery.Inspect(RecoveryToken.New().Encode(), LinkGetter(StoredLink(expiresAt: Now)),
            Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RecoveryLinkExpired>(error.Value));
    }

    [Fact]
    public async Task Should_Return_Usable_Link_When_It_Has_Not_Expired()
    {
        var token = RecoveryToken.New();

        var result = await PasskeyRecovery.Inspect(token.Encode(), LinkGetter(StoredLink(Now.AddMinutes(1))), Now,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(link =>
        {
            Assert.Equal(token.Hash, link.Hash);
            Assert.Equal("user-1", link.UserId.ToString());
            Assert.Equal(LinkETag, link.ETag);
        });
    }

    #endregion

    #region Confirm Tests

    [Fact]
    public async Task Should_Not_Consume_Link_When_It_Has_Expired()
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Success(new Unit()));

        var result = await PasskeyRecovery.Confirm(RecoveryToken.New().Encode(),
            LinkGetter(StoredLink(Now.AddMinutes(-1))), consumer.Consume, UserById(AUser),
            Substitute.For<IPasswordlessClient>(), Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RecoveryLinkExpired>(error.Value));
        Assert.False(consumer.Called);
    }

    public static TheoryData<StorageError> LostRaceErrors() =>
    [
        new StorageError.Conflict(typeof(object)),
        new StorageError.NotFound(typeof(object))
    ];

    [Theory]
    [MemberData(nameof(LostRaceErrors))]
    public async Task Should_Report_Invalid_When_Another_Request_Consumed_The_Link(StorageError consumeError)
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Failure(consumeError));

        var result = await PasskeyRecovery.Confirm(RecoveryToken.New().Encode(),
            LinkGetter(StoredLink(Now.AddMinutes(1))), consumer.Consume, UserById(AUser),
            Substitute.For<IPasswordlessClient>(), Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RecoveryLinkInvalid>(error.Value));
    }

    [Fact]
    public async Task Should_Keep_StorageError_When_Consume_Fails_For_Another_Reason()
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Failure(
            new StorageError.RequestFailed("table storage request", new Exception("boom"))));

        var result = await PasskeyRecovery.Confirm(RecoveryToken.New().Encode(),
            LinkGetter(StoredLink(Now.AddMinutes(1))), consumer.Consume, UserById(AUser),
            Substitute.For<IPasswordlessClient>(), Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
    }

    [Fact]
    public async Task Should_Fail_With_UserNotFound_When_The_Link_User_No_Longer_Exists()
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Success(new Unit()));

        var result = await PasskeyRecovery.Confirm(RecoveryToken.New().Encode(),
            LinkGetter(StoredLink(Now.AddMinutes(1))), consumer.Consume, UserById(new NotAStoredUser()),
            Substitute.For<IPasswordlessClient>(), Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.UserNotFound>(error.Value));
    }

    [Fact]
    public async Task Should_Consume_Link_And_Return_Register_Token_When_Link_Is_Usable()
    {
        var token = RecoveryToken.New();
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Success(new Unit()));
        var passwordlessClient = Substitute.For<IPasswordlessClient>();
        passwordlessClient.CreateRegisterTokenAsync(Arg.Any<RegisterOptions>(), Arg.Any<CancellationToken>())
            .Returns(new RegisterTokenResponse("register-token"));

        var result = await PasskeyRecovery.Confirm(token.Encode(), LinkGetter(StoredLink(Now.AddMinutes(1))),
            consumer.Consume, UserById(AUser), passwordlessClient, Now, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(registration =>
        {
            Assert.Equal("register-token", registration.Token.Token);
            Assert.Equal("user-1", registration.UserId);
        });
        Assert.Equal((token.Hash, LinkETag), consumer.ConsumedWith);
    }

    #endregion

    #region Test Helpers

    private static ValidStoredUser AUser =>
        new(Email.FromString("someone@example.com"), NoEmptyString.FromString("user-1"), UserRole.User());

    private static FoundRecoveryLink StoredLink(DateTimeOffset expiresAt) =>
        new(NoEmptyString.FromString("user-1"), expiresAt, LinkETag);

    private static ExistentUserGetterByEmail UserByEmail(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    private static ExistentUserGetterById UserById(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    private static RecoveryLinkGetter LinkGetter(StoredRecoveryLink link) =>
        (_, _) => Task.FromResult(Result<StoredRecoveryLink, StorageError>.Success(link));

    private sealed class RecordingSaver
    {
        public (RecoveryTokenHash Hash, NoEmptyString UserId, DateTimeOffset ExpiresAt)? Saved { get; private set; }

        public Task<Result<Unit, StorageError>> Save(RecoveryTokenHash hash, NoEmptyString userId,
            DateTimeOffset expiresAt, CancellationToken cancellationToken)
        {
            Saved = (hash, userId, expiresAt);
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        }
    }

    private sealed class RecordingSender
    {
        public ImmutableArray<DomainMessage> Sent { get; private set; } = [];

        public Task<Result<Unit, DeliveryError>> Send(IEnumerable<DomainMessage> messages,
            CancellationToken cancellationToken)
        {
            Sent = [.. messages];
            return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
        }
    }

    private sealed class RecordingConsumer(Result<Unit, StorageError> outcome)
    {
        public (RecoveryTokenHash Hash, ETag ETag)? ConsumedWith { get; private set; }

        public bool Called => ConsumedWith is not null;

        public Task<Result<Unit, StorageError>> Consume(RecoveryTokenHash hash, ETag etag,
            CancellationToken cancellationToken)
        {
            ConsumedWith = (hash, etag);
            return Task.FromResult(outcome);
        }
    }

    #endregion
}
