using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Passkeys;
using Passwordless;

namespace AnimeFeedManager.Features.Tests.User.Passkeys;

public class UserPasskeysTests
{
    private static readonly NoEmptyString UserId = NoEmptyString.FromString("user-1");
    private static readonly CredentialId Current = Id(1);

    #region Selection Guard Tests

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Selection_Is_Empty()
    {
        var client = ClientListing([Credential(1), Credential(2)]);

        var result = await UserPasskeys.Remove(UserId, ["", "  "], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        await AssertNothingDeleted(client);
    }

    [Fact]
    public async Task Should_Reject_With_ValidationError_When_Selection_Has_Malformed_Id()
    {
        var client = ClientListing([Credential(1), Credential(2)]);

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode(), "***"], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        await AssertNothingDeleted(client);
    }

    [Fact]
    public async Task Should_Reject_Whole_Selection_When_It_Contains_An_Unowned_Passkey()
    {
        var client = ClientListing([Credential(1), Credential(2)]);

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode(), Id(9).Encode()], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        await AssertNothingDeleted(client);
    }

    [Fact]
    public async Task Should_Reject_Whole_Selection_When_It_Contains_The_Current_Passkey()
    {
        var client = ClientListing([Credential(1), Credential(2)]);

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode(), Current.Encode()], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsAssignableFrom<ValidationError>(error.Value));
        await AssertNothingDeleted(client);
    }

    #endregion

    #region Removal Tests

    [Fact]
    public async Task Should_Report_Removed_And_Remaining_When_All_Deletes_Succeed()
    {
        var client = ClientListing([Credential(1), Credential(2), Credential(3)], [Credential(1)]);

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode(), Id(3).Encode()], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(removal =>
        {
            Assert.Equal([Id(2), Id(3)], removal.Removed.Select(p => p.Id).OrderBy(Encoded));
            Assert.Empty(removal.NotRemoved);
            Assert.Equal([Current], removal.Remaining.Select(p => p.Id));
        });
    }

    [Fact]
    public async Task Should_Report_NotRemoved_When_A_Delete_Fails()
    {
        var client = ClientListing([Credential(1), Credential(2), Credential(3)], [Credential(1), Credential(3)]);
        client.DeleteCredentialAsync(Arg.Is<byte[]>(bytes => bytes.SequenceEqual(new byte[] { 3 })),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new Exception("boom")));

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode(), Id(3).Encode()], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnSuccess(removal =>
        {
            Assert.Equal([Id(2)], removal.Removed.Select(p => p.Id));
            Assert.Equal([Id(3)], removal.NotRemoved.Select(p => p.Id));
        });
    }

    [Fact]
    public async Task Should_Fail_With_AuthError_When_Passkeys_Cannot_Be_Listed()
    {
        var client = Substitute.For<IPasswordlessClient>();
        client.ListCredentialsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<Credential>>(new Exception("boom")));

        var result = await UserPasskeys.Remove(UserId, [Id(2).Encode()], Current, client,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<AuthError.RequestFailed>(error.Value));
        await AssertNothingDeleted(client);
    }

    #endregion

    #region Test Helpers

    private static CredentialId Id(byte value) => CredentialId.FromBytes([value]);

    private static string Encoded(CredentialId id) => id.Encode();

    private static Credential Credential(byte id) => new(
        new CredentialDescriptor([id]), [], [], 0, "none",
        new DateTime(2026, 1, 1), Guid.Empty, new DateTime(2026, 12, 1),
        "example.com", "https://example.com", "", "Chrome on Linux", "", "user-1", null, null, null);

    /// <summary>Each listing call returns the next array; the last one repeats.</summary>
    private static IPasswordlessClient ClientListing(params Credential[][] listings)
    {
        var client = Substitute.For<IPasswordlessClient>();
        var responses = listings.Select(IReadOnlyList<Credential> (listing) => listing).ToArray();
        client.ListCredentialsAsync(UserId.ToString(), Arg.Any<CancellationToken>())
            .Returns(responses[0], responses[1..]);
        return client;
    }

    private static Task AssertNothingDeleted(IPasswordlessClient client) =>
        client.DidNotReceive().DeleteCredentialAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());

    #endregion
}
