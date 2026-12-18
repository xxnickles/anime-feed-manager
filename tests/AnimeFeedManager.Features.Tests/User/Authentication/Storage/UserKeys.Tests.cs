using System.Text.RegularExpressions;
using AnimeFeedManager.Features.User.Authentication.Storage;

namespace AnimeFeedManager.Features.Tests.User.Authentication.Storage;

public partial class UserKeysTests
{
    [Fact]
    public void Should_Lowercase_And_Trim_When_Normalizing_Email()
    {
        var normalized = UserKeys.NormalizeEmail("  Someone@Example.COM ");

        Assert.Equal("someone@example.com", normalized);
    }

    [Fact]
    public void Should_Build_Same_Partition_When_Emails_Differ_Only_In_Case_And_Whitespace()
    {
        var partition = UserKeys.EmailPartition("someone@example.com");

        Assert.Equal(partition, UserKeys.EmailPartition(" SomeOne@Example.com "));
    }

    [Fact]
    public void Should_Build_Different_Partitions_When_Emails_Differ()
    {
        Assert.NotEqual(UserKeys.EmailPartition("someone@example.com"), UserKeys.EmailPartition("other@example.com"));
    }

    [Fact]
    public void Should_Prefix_Lowercase_Sha256_Hex_When_Building_Partition()
    {
        var partition = UserKeys.EmailPartition("someone@example.com");

        Assert.Matches(EmailPartitionShape(), partition);
    }

    [Theory]
    [InlineData("first/last@example.com")]
    [InlineData("first#last@example.com")]
    [InlineData("first?last@example.com")]
    public void Should_Exclude_Forbidden_Key_Characters_When_Email_Contains_Them(string email)
    {
        var partition = UserKeys.EmailPartition(email);

        Assert.Matches(EmailPartitionShape(), partition);
    }

    [GeneratedRegex("^email-[0-9a-f]{64}$")]
    private static partial Regex EmailPartitionShape();
}
