using System.Text.RegularExpressions;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Storage;

namespace AnimeFeedManager.Features.Tests.User.Passkeys.Storage;

public partial class PasskeyKeysTests
{
    [Fact]
    public void Should_Build_Same_Row_When_Credential_Ids_Have_Same_Bytes()
    {
        Assert.Equal(PasskeyKeys.Row(CredentialId.FromBytes([1, 2, 3])), PasskeyKeys.Row(CredentialId.FromBytes([1, 2, 3])));
    }

    [Fact]
    public void Should_Build_Different_Rows_When_Credential_Ids_Differ()
    {
        Assert.NotEqual(PasskeyKeys.Row(CredentialId.FromBytes([1, 2, 3])), PasskeyKeys.Row(CredentialId.FromBytes([1, 2, 4])));
    }

    [Fact]
    public void Should_Stay_Within_Key_Limit_When_Credential_Id_Has_Maximum_Length()
    {
        var row = PasskeyKeys.Row(CredentialId.FromBytes(new byte[1023]));

        Assert.Matches(RowShape(), row);
    }

    [Fact]
    public void Should_Fall_Inside_Prefix_Range_When_Building_Row()
    {
        var row = PasskeyKeys.Row(CredentialId.FromBytes([255, 255, 255]));

        Assert.True(string.CompareOrdinal(row, PasskeyKeys.RowPrefix) >= 0);
        Assert.True(string.CompareOrdinal(row, "passkey.") < 0);
    }

    [Fact]
    public void Should_Sort_User_And_Email_Index_Rows_Outside_Prefix_Range()
    {
        Assert.False(InPrefixRange("user"));
        Assert.False(InPrefixRange("index"));
    }

    private static bool InPrefixRange(string rowKey) =>
        string.CompareOrdinal(rowKey, PasskeyKeys.RowPrefix) >= 0 && string.CompareOrdinal(rowKey, "passkey.") < 0;

    [GeneratedRegex("^passkey-[0-9a-f]{64}$")]
    private static partial Regex RowShape();
}
