using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.LoginProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys;
using static AnimeFeedManager.Features.Tests.Helpers.TestPasskeys;

namespace AnimeFeedManager.Features.Tests.User.Authentication.LoginProcess;

public class PasskeySignInTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly NoEmptyString UserId = NoEmptyString.FromString("user-1");
    private static readonly VerifiedPasskeyUse Use = new(UserId, Id(1), 7, true);

    [Fact]
    public async Task Should_Return_User_And_Record_Use_When_User_Exists()
    {
        var recorder = new RecordingRecorder(Result<Unit, StorageError>.Success(new Unit()));

        var result = await PasskeySignIn.Complete(Use, Now, UserById(AUser), recorder.Record,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(signedIn =>
        {
            Assert.Equal(AUser, signedIn.User);
            Assert.Equal(Id(1), signedIn.CredentialId);
        });
        Assert.Equal((UserId, Id(1), 7u, true, Now), recorder.Recorded);
    }

    [Fact]
    public async Task Should_Fail_With_UserNotFound_And_Not_Record_When_User_Is_Missing()
    {
        var recorder = new RecordingRecorder(Result<Unit, StorageError>.Success(new Unit()));

        var result = await PasskeySignIn.Complete(Use, Now, UserById(new NotAStoredUser()), recorder.Record,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.UserNotFound>(error.Value));
        Assert.Null(recorder.Recorded);
    }

    [Fact]
    public async Task Should_Fail_When_Recording_The_Use_Fails()
    {
        var recorder = new RecordingRecorder(Result<Unit, StorageError>.Failure(new StorageError.NotFound(typeof(object))));

        var result = await PasskeySignIn.Complete(Use, Now, UserById(AUser), recorder.Record,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.NotFound>(error.Value));
    }

    private static ValidStoredUser AUser => new(Email.FromString("someone@example.com"), UserId, UserRole.User());

    private static ExistentUserGetterById UserById(StoredUser user) =>
        (_, _) => Task.FromResult(Result<StoredUser, StorageError>.Success(user));

    private sealed class RecordingRecorder(Result<Unit, StorageError> outcome)
    {
        public (NoEmptyString UserId, CredentialId Id, uint SignCount, bool IsBackedUp, DateTimeOffset UsedAt)? Recorded
        {
            get;
            private set;
        }

        public Task<Result<Unit, StorageError>> Record(NoEmptyString userId, CredentialId id, uint signCount,
            bool isBackedUp, DateTimeOffset usedAt, CancellationToken cancellationToken)
        {
            Recorded = (userId, id, signCount, isBackedUp, usedAt);
            return Task.FromResult(outcome);
        }
    }
}
