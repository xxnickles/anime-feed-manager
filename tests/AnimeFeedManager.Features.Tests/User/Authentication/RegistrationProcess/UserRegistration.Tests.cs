using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using static AnimeFeedManager.Features.Tests.Helpers.TestPasskeys;

namespace AnimeFeedManager.Features.Tests.User.Authentication.RegistrationProcess;

public class UserRegistrationTests
{
    private static readonly Email AnEmail = Email.FromString("someone@example.com");

    private static readonly NewRegistration Registration =
        new(AnEmail, NoEmptyString.FromString("new-user"));

    #region Start Tests

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Email_Is_Invalid()
    {
        var result = await UserRegistration.Start("not-an-email", UserByEmail(new NotAStoredUser()),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
    }

    [Fact]
    public async Task Should_Fail_With_UserAlreadyExists_When_Email_Is_Registered()
    {
        var result = await UserRegistration.Start(AnEmail, UserByEmail(ExistingUser()),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.UserAlreadyExists>(error.Value));
    }

    [Fact]
    public async Task Should_Pick_A_User_Id_When_Email_Is_New()
    {
        var result = await UserRegistration.Start(AnEmail, UserByEmail(new NotAStoredUser()),
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(registration =>
        {
            Assert.Equal(AnEmail, registration.Email);
            Assert.False(string.IsNullOrWhiteSpace(registration.UserId));
        });
    }

    #endregion

    #region Complete Tests

    [Fact]
    public async Task Should_Store_Passkey_And_User_When_Email_Is_Unclaimed()
    {
        var storage = new RegistrationStorage(indexTaken: false, existingUser: new NotAStoredUser());

        var result = await Complete(storage);

        result.AssertOnSuccess(user =>
        {
            Assert.Equal(Registration.UserId, user.UserId);
            Assert.Equal(UserRole.User(), user.Role);
        });
        Assert.Equal(Registration.UserId, storage.IndexedUserId);
        Assert.Equal([Id(1)], storage.Passkeys.Stored.Select(p => p.Id));
        Assert.Equal(Registration.UserId.ToString(), storage.SavedUserId);
        Assert.Single(storage.Sent);
    }

    [Fact]
    public async Task Should_Fail_With_UserAlreadyExists_When_Email_Belongs_To_A_User()
    {
        var storage = new RegistrationStorage(indexTaken: true, existingUser: ExistingUser());

        var result = await Complete(storage);

        result.AssertOnError(error => Assert.IsType<AuthError.UserAlreadyExists>(error.Value));
        Assert.Null(storage.IndexedUserId);
        Assert.Empty(storage.Passkeys.Stored);
        Assert.Null(storage.SavedUserId);
    }

    [Fact]
    public async Task Should_Take_Over_Claim_When_Its_User_Row_Is_Missing()
    {
        var storage = new RegistrationStorage(indexTaken: true, existingUser: new NotAStoredUser());

        var result = await Complete(storage);

        result.AssertSuccess();
        Assert.Equal(Registration.UserId, storage.IndexedUserId);
        Assert.Equal(Registration.UserId.ToString(), storage.SavedUserId);
    }

    [Fact]
    public async Task Should_Fail_With_PasskeyAlreadyRegistered_When_Passkey_Id_Is_Taken()
    {
        var storage = new RegistrationStorage(indexTaken: false, existingUser: new NotAStoredUser(), Passkey(1));

        var result = await Complete(storage);

        result.AssertOnError(error => Assert.IsType<AuthError.PasskeyAlreadyRegistered>(error.Value));
        Assert.Null(storage.SavedUserId);
    }

    [Fact]
    public async Task Should_Keep_StorageError_When_Claiming_Email_Fails()
    {
        var storage = new RegistrationStorage(indexTaken: false, existingUser: new NotAStoredUser())
        {
            IndexFailure = new StorageError.RequestFailed("insert", new Exception("boom"))
        };

        var result = await Complete(storage);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
        Assert.Empty(storage.Passkeys.Stored);
    }

    #endregion

    #region Test Helpers

    private static ValidStoredUser ExistingUser() =>
        new(AnEmail, NoEmptyString.FromString("existing-user"), UserRole.User());

    private static ExistentUserGetterByEmail UserByEmail(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    private static Task<Result<ValidStoredUser, RegistrationError>> Complete(RegistrationStorage storage) =>
        UserRegistration.Complete(Registration, Passkey(1), storage.AddIndex, storage.ReplaceIndex,
            UserByEmail(storage.ExistingUser), storage.Passkeys.Add, storage.SaveUser, storage.Send,
            TestContext.Current.CancellationToken);

    private sealed class RegistrationStorage(bool indexTaken, StoredUser existingUser, params StoredPasskey[] passkeys)
    {
        public StoredUser ExistingUser { get; } = existingUser;

        public InMemoryPasskeys Passkeys { get; } = new(passkeys);

        public StorageError? IndexFailure { get; init; }

        public string? IndexedUserId { get; private set; }

        public string? SavedUserId { get; private set; }

        public ImmutableArray<DomainMessage> Sent { get; private set; } = [];

        public Task<Result<Unit, StorageError>> AddIndex(Email email, string userId, CancellationToken token)
        {
            if (IndexFailure is not null)
                return Task.FromResult(Result<Unit, StorageError>.Failure(IndexFailure));
            if (indexTaken)
                return Task.FromResult(Result<Unit, StorageError>.Failure(new StorageError.AlreadyExists(typeof(object))));

            IndexedUserId = userId;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        }

        public Task<Result<Unit, StorageError>> ReplaceIndex(Email email, string userId, CancellationToken token)
        {
            IndexedUserId = userId;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        }

        public Task<Result<Unit, StorageError>> SaveUser(Email email, string userId, UserRole role,
            CancellationToken token)
        {
            SavedUserId = userId;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        }

        public Task<Result<Unit, DeliveryError>> Send(IEnumerable<DomainMessage> messages, CancellationToken token)
        {
            Sent = [.. messages];
            return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
        }
    }

    #endregion
}
