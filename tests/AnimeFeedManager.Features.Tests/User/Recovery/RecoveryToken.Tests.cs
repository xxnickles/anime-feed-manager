using System.Buffers.Text;
using AnimeFeedManager.Features.User.Recovery;

namespace AnimeFeedManager.Features.Tests.User.Recovery;

public class RecoveryTokenTests
{
    [Fact]
    public void Should_Produce_Same_Hash_When_Encoded_Token_Is_Parsed_Back()
    {
        var token = RecoveryToken.New();

        var parsed = RecoveryToken.Parse(token.Encode()).AsResult();

        parsed.AssertOnSuccess(p => Assert.Equal(token.Hash, p.Hash));
    }

    [Fact]
    public void Should_Hash_To_Lowercase_Hex_Sha256_When_Token_Is_Created()
    {
        var hash = RecoveryToken.New().Hash.Value;

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]+$", hash);
    }

    [Fact]
    public void Should_Produce_Different_Tokens_When_Created_Twice()
    {
        Assert.NotEqual(RecoveryToken.New().Encode(), RecoveryToken.New().Encode());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a token!")]
    public void Should_Reject_Value_When_It_Is_Not_Base64Url(string value)
    {
        RecoveryToken.Parse(value).AsResult().AssertError();
    }

    [Theory]
    [InlineData(16)]
    [InlineData(31)]
    [InlineData(33)]
    public void Should_Reject_Value_When_It_Does_Not_Decode_To_32_Bytes(int byteLength)
    {
        var value = Base64Url.EncodeToString(new byte[byteLength]);

        RecoveryToken.Parse(value).AsResult().AssertError();
    }
}
