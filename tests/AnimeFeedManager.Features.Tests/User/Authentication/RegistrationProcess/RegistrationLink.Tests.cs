using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.Events;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.EmailLinks;
using Azure;

namespace AnimeFeedManager.Features.Tests.User.Authentication.RegistrationProcess;

public class RegistrationLinkTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly ETag LinkETag = new("W/\"etag-1\"");
    private static readonly Email AnEmail = Email.FromString("someone@example.com");
    private static readonly NoEmptyString AUserId = NoEmptyString.FromString("new-user");
    private static readonly NewRegistration Registration = new(AnEmail, AUserId);

    #region RequestLink Tests

    [Fact]
    public async Task Should_Queue_Request_When_Email_Is_Valid_And_Permitted()
    {
        var sender = new RecordingSender();

        var result = await RegistrationLink.RequestLink("someone@example.com", _ => true, sender.Send,
            TestContext.Current.CancellationToken);

        result.AssertSuccess();
        var request = Assert.IsType<RegistrationLinkRequested>(Assert.Single(sender.Sent));
        Assert.Equal("someone@example.com", request.Email);
    }

    [Fact]
    public async Task Should_Fail_With_EmailLinkRateLimited_And_Queue_Nothing_When_Not_Permitted()
    {
        var sender = new RecordingSender();

        var result = await RegistrationLink.RequestLink("someone@example.com", _ => false, sender.Send,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkRateLimited>(error.Value));
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_Omitting_The_Input_When_Email_Is_Malformed()
    {
        var sender = new RecordingSender();
        var permitAsked = false;

        var result = await RegistrationLink.RequestLink("x y someone@example.com", _ => permitAsked = true,
            sender.Send, TestContext.Current.CancellationToken);

        result.AssertOnError(error =>
        {
            var fields = Assert.IsType<ValidationError.Fields>(error.Value);
            Assert.DoesNotContain(fields.Errors.SelectMany(field => field.Errors),
                message => message.Contains("someone@example.com"));
        });
        Assert.False(permitAsked);
        Assert.Empty(sender.Sent);
    }

    #endregion

    #region IssueLink Tests

    [Fact]
    public async Task Should_Save_Link_With_New_User_Id_When_Email_Is_Not_Registered()
    {
        var saver = new RecordingSaver();

        var result = await RegistrationLink.IssueLink("someone@example.com", UserByEmail(new NotAStoredUser()),
            saver.Save, Now, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(issued =>
        {
            Assert.Equal(AnEmail, issued.Registration.Email);
            Assert.False(string.IsNullOrWhiteSpace(issued.Registration.UserId));
            Assert.Equal(Now + RegistrationLink.LinkLifetime, issued.ExpiresAt);
            Assert.Equal((issued.Token.Hash, AnEmail, issued.Registration.UserId, issued.ExpiresAt), saver.Saved);
        });
    }

    [Fact]
    public async Task Should_Fail_With_Warning_And_Save_Nothing_When_Email_Is_Registered()
    {
        var saver = new RecordingSaver();
        var existing = new ValidStoredUser(AnEmail, NoEmptyString.FromString("existing"), UserRole.User());

        var result = await RegistrationLink.IssueLink("someone@example.com", UserByEmail(existing), saver.Save, Now,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<Warning>(error.Value));
        Assert.Null(saver.Saved);
    }

    [Fact]
    public async Task Should_Fail_With_ValidationError_When_Queued_Email_Is_Malformed()
    {
        var saver = new RecordingSaver();

        var result = await RegistrationLink.IssueLink("not-an-email", UserByEmail(new NotAStoredUser()), saver.Save,
            Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<ValidationError.Fields>(error.Value));
        Assert.Null(saver.Saved);
    }

    #endregion

    #region Inspect Tests

    [Fact]
    public async Task Should_Return_Registration_When_Link_Is_Unexpired()
    {
        var result = await RegistrationLink.Inspect(EmailLinkToken.New().Encode(),
            LinkGetter(StoredLink(Now.AddMinutes(5))), Now, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(link =>
        {
            Assert.Equal(Registration, link.Registration);
            Assert.Equal(LinkETag, link.ETag);
        });
    }

    [Fact]
    public async Task Should_Fail_With_EmailLinkExpired_When_Link_Has_Expired()
    {
        var result = await RegistrationLink.Inspect(EmailLinkToken.New().Encode(), LinkGetter(StoredLink(Now)), Now,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkExpired>(error.Value));
    }

    [Fact]
    public async Task Should_Fail_With_EmailLinkInvalid_When_Link_Does_Not_Exist()
    {
        var result = await RegistrationLink.Inspect(EmailLinkToken.New().Encode(), LinkGetter(new NoRegistrationLink()),
            Now, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkInvalid>(error.Value));
    }

    [Fact]
    public async Task Should_Fail_With_EmailLinkInvalid_When_Token_Is_Malformed()
    {
        var result = await RegistrationLink.Inspect("not-a-token", LinkGetter(StoredLink(Now.AddMinutes(5))), Now,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkInvalid>(error.Value));
    }

    #endregion

    #region Redeem Tests

    [Fact]
    public async Task Should_Consume_Link_And_Return_Registration_When_Passkey_Was_Made_For_It()
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Success(new Unit()));

        var result = await Redeem(Registration, StoredLink(Now.AddMinutes(5)), consumer);

        result.AssertOnSuccess(registration => Assert.Equal(Registration, registration));
        Assert.Equal(LinkETag, consumer.ConsumedWith?.ETag);
    }

    [Theory]
    [InlineData("other@example.com", "new-user")]
    [InlineData("someone@example.com", "other-user")]
    public async Task Should_Fail_With_EmailLinkInvalid_And_Keep_Link_When_Passkey_Was_Made_For_Someone_Else(
        string email, string userId)
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Success(new Unit()));
        var attested = new NewRegistration(Email.FromString(email), NoEmptyString.FromString(userId));

        var result = await Redeem(attested, StoredLink(Now.AddMinutes(5)), consumer);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkInvalid>(error.Value));
        Assert.False(consumer.Called);
    }

    [Fact]
    public async Task Should_Fail_With_EmailLinkInvalid_When_Another_Request_Consumed_The_Link_First()
    {
        var consumer = new RecordingConsumer(
            Result<Unit, StorageError>.Failure(new StorageError.Conflict(typeof(object))));

        var result = await Redeem(Registration, StoredLink(Now.AddMinutes(5)), consumer);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkInvalid>(error.Value));
    }

    [Fact]
    public async Task Should_Fail_With_EmailLinkExpired_And_Keep_Link_When_Link_Has_Expired()
    {
        var consumer = new RecordingConsumer(Result<Unit, StorageError>.Success(new Unit()));

        var result = await Redeem(Registration, StoredLink(Now), consumer);

        result.AssertOnError(error => Assert.IsType<AuthError.EmailLinkExpired>(error.Value));
        Assert.False(consumer.Called);
    }

    #endregion

    #region Test Helpers

    private static Task<Result<NewRegistration, RegistrationError>> Redeem(NewRegistration attested,
        StoredRegistrationLink link, RecordingConsumer consumer) =>
        RegistrationLink.Redeem(EmailLinkToken.New().Encode(), attested, LinkGetter(link), consumer.Consume, Now,
            TestContext.Current.CancellationToken);

    private static FoundRegistrationLink StoredLink(DateTimeOffset expiresAt) => new(AnEmail, AUserId, expiresAt, LinkETag);

    private static ExistentUserGetterByEmail UserByEmail(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    private static RegistrationLinkGetter LinkGetter(StoredRegistrationLink link) =>
        (_, _) => Task.FromResult(Result<StoredRegistrationLink, StorageError>.Success(link));

    private sealed class RecordingSaver
    {
        public (EmailLinkTokenHash Hash, Email Email, NoEmptyString UserId, DateTimeOffset ExpiresAt)? Saved
        {
            get;
            private set;
        }

        public Task<Result<Unit, StorageError>> Save(EmailLinkTokenHash hash, Email email, NoEmptyString userId,
            DateTimeOffset expiresAt, CancellationToken cancellationToken)
        {
            Saved = (hash, email, userId, expiresAt);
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
        public (EmailLinkTokenHash Hash, ETag ETag)? ConsumedWith { get; private set; }

        public bool Called => ConsumedWith is not null;

        public Task<Result<Unit, StorageError>> Consume(EmailLinkTokenHash hash, ETag etag,
            CancellationToken cancellationToken)
        {
            ConsumedWith = (hash, etag);
            return Task.FromResult(outcome);
        }
    }

    #endregion
}
