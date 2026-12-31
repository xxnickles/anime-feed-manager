using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Events;
using static AnimeFeedManager.Features.Tests.Helpers.TestPasskeys;

namespace AnimeFeedManager.Features.Tests.User.Passkeys;

public class UserPasskeysTests
{
    private static readonly NoEmptyString UserId = NoEmptyString.FromString("user-1");
    private static readonly PasskeyOwner Owner = new(UserId, Email.FromString("someone@example.com"));
    private static readonly CredentialId Current = Id(1);

    #region Selection Guard Tests

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Selection_Is_Empty()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2)]);

        var result = await Remove(store, "", "  ");

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        Assert.Equal(0, store.Deletes);
    }

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Selection_Has_Malformed_Id()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2)]);

        var result = await Remove(store, Id(2).Encode(), "***");

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        Assert.Equal(0, store.Deletes);
    }

    [Fact]
    public async Task Should_Reject_Whole_Selection_When_It_Contains_An_Unowned_Passkey()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2)]);

        var result = await Remove(store, Id(2).Encode(), Id(9).Encode());

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        Assert.Equal(0, store.Deletes);
    }

    [Fact]
    public async Task Should_Reject_Whole_Selection_When_It_Contains_The_Current_Passkey()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2)]);

        var result = await Remove(store, Id(2).Encode(), Current.Encode());

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        Assert.Equal(0, store.Deletes);
    }

    #endregion

    #region Removal Tests

    [Fact]
    public async Task Should_Report_Removed_And_Remaining_When_All_Deletes_Succeed()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2), Passkey(3)]);

        var result = await Remove(store, Id(2).Encode(), Id(3).Encode());

        result.AssertOnSuccess(removal =>
        {
            Assert.Equal([Id(2), Id(3)], removal.Removed.Select(p => p.Id).OrderBy(id => id.Encode()));
            Assert.Empty(removal.NotRemoved);
            Assert.Equal([Current], removal.Remaining.Select(p => p.Id));
        });
    }

    [Fact]
    public async Task Should_Report_NotRemoved_When_A_Delete_Fails()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2), Passkey(3)], Id(3));

        var result = await Remove(store, Id(2).Encode(), Id(3).Encode());

        result.AssertOnSuccess(removal =>
        {
            Assert.Equal([Id(2)], removal.Removed.Select(p => p.Id));
            Assert.Equal([Id(3)], removal.NotRemoved.Select(p => p.Id));
        });
    }

    [Fact]
    public async Task Should_Fail_With_StorageError_When_Passkeys_Cannot_Be_Listed()
    {
        var store = new InMemoryPasskeys([Passkey(1), Passkey(2)]);

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode()], Current,
            (_, _) => Task.FromResult(Result<ImmutableArray<StoredPasskey>, StorageError>.Failure(
                new StorageError.RequestFailed("query", new Exception("boom")))),
            store.Remove, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<StorageError.RequestFailed>(error.Value));
        Assert.Equal(0, store.Deletes);
    }

    #endregion

    #region Add Tests

    [Fact]
    public async Task Should_Store_Passkey_When_Its_Id_Is_New()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await UserPasskeys.Add(UserId, Passkey(2), store.Add, TestContext.Current.CancellationToken);

        result.AssertSuccess();
        Assert.Equal([Id(1), Id(2)], store.Stored.Select(p => p.Id));
    }

    [Fact]
    public async Task Should_Fail_With_PasskeyAlreadyRegistered_When_Id_Is_Taken()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await UserPasskeys.Add(UserId, Passkey(1), store.Add, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.PasskeyAlreadyRegistered>(error.Value));
    }

    [Fact]
    public async Task Should_Queue_Owner_Notice_When_Passkey_Is_Added()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);
        ImmutableArray<DomainMessage> sent = [];

        var result = await UserPasskeys.AddWithNotice(Owner, Passkey(2), store.Add, (messages, _) =>
        {
            sent = [.. messages];
            return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
        }, TestContext.Current.CancellationToken);

        result.AssertSuccess();
        Assert.Equal(new PasskeyAdded(Owner.UserId, Owner.Email), Assert.Single(sent));
    }

    [Fact]
    public async Task Should_Queue_No_Notice_When_Passkey_Id_Is_Taken()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);
        var sent = false;

        var result = await UserPasskeys.AddWithNotice(Owner, Passkey(1), store.Add, (_, _) =>
        {
            sent = true;
            return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
        }, TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.PasskeyAlreadyRegistered>(error.Value));
        Assert.False(sent);
    }

    [Fact]
    public async Task Should_Keep_The_Added_Passkey_When_The_Notice_Cannot_Be_Queued()
    {
        var store = new InMemoryPasskeys([]);

        var result = await UserPasskeys.AddWithNotice(Owner, Passkey(1), store.Add,
            (_, _) => Task.FromResult(Result<Unit, DeliveryError>.Failure(
                new DeliveryError.NotDelivered([], new Exception("boom")))),
            TestContext.Current.CancellationToken);

        result.AssertSuccess();
        Assert.Equal([Id(1)], store.Stored.Select(p => p.Id));
    }

    #endregion

    #region Rename Tests

    [Fact]
    public async Task Should_Store_Trimmed_Name_When_Name_Is_Valid()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await Rename(store, Id(1).Encode(), "  Laptop  ");

        result.AssertSuccess();
        Assert.Equal("Laptop", store.Stored[0].Name);
    }

    [Fact]
    public async Task Should_Accept_Name_When_It_Has_Maximum_Length()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await Rename(store, Id(1).Encode(), new string('a', UserPasskeys.NameMaxLength));

        result.AssertSuccess();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Should_Reject_With_ValidationError_When_Name_Is_Blank(string name)
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await Rename(store, Id(1).Encode(), name);

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        Assert.Equal("Passkey 1", store.Stored[0].Name);
    }

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Name_Is_Too_Long()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await Rename(store, Id(1).Encode(), new string('a', UserPasskeys.NameMaxLength + 1));

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
    }

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Credential_Id_Is_Malformed()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await Rename(store, "***", "Laptop");

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
    }

    [Fact]
    public async Task Should_Fail_With_NotFound_When_Passkey_Is_Not_Owned()
    {
        var store = new InMemoryPasskeys([Passkey(1)]);

        var result = await Rename(store, Id(9).Encode(), "Laptop");

        result.AssertOnError(error => Assert.IsType<StorageError.NotFound>(error.Value));
    }

    #endregion

    #region DefaultName Tests

    [Fact]
    public void Should_Name_After_Creation_Date_When_Building_Default_Name()
    {
        var name = UserPasskeys.DefaultName(new DateTimeOffset(2026, 12, 17, 23, 0, 0, TimeSpan.Zero));

        Assert.Equal("Passkey (Dec 17, 2026)", name);
    }

    #endregion

    #region Test Helpers

    private static Task<Result<PasskeyRemoval, PasskeyRemovalError>> Remove(InMemoryPasskeys store,
        params string[] selected) =>
        UserPasskeys.Remove(UserId, selected, Current, store.GetAll, store.Remove,
            TestContext.Current.CancellationToken);

    private static Task<Result<Unit, PasskeyRenameError>> Rename(InMemoryPasskeys store, string credentialId,
        string name) =>
        UserPasskeys.Rename(UserId, credentialId, name, store.Rename, TestContext.Current.CancellationToken);

    #endregion
}
