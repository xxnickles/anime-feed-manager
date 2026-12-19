namespace AnimeFeedManager.Shared.Tests.Types;

public class EmailTests
{
    [Theory]
    [InlineData("someone@example.com")]
    [InlineData("Some.One@Example.COM")]
    [InlineData("first.last+tag@sub.example.co.uk")]
    [InlineData("o'brien@example.com")]
    public void Should_Accept_When_Input_Is_Only_An_Address(string value)
    {
        Assert.True(Email.IsEmail(value));
    }

    [Theory]
    [InlineData("x y someone@example.com")]
    [InlineData("someone@example.com junk")]
    [InlineData("someone@example.com<b>")]
    [InlineData("someone@example.com\n")]
    [InlineData(" someone@example.com")]
    [InlineData("someone@example.com\u200B")]
    public void Should_Reject_When_Address_Is_Surrounded_By_Other_Text(string value)
    {
        Assert.False(Email.IsEmail(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("someone")]
    [InlineData("someone@")]
    [InlineData("@example.com")]
    [InlineData("some..one@example.com")]
    [InlineData("someone@-example.com")]
    public void Should_Reject_When_Input_Is_Not_An_Address(string value)
    {
        Assert.False(Email.IsEmail(value));
    }

    [Fact]
    public void Should_Reject_When_Address_Has_A_Non_Ascii_Case_Equivalent()
    {
        Assert.False(Email.IsEmail("\u212Aate@example.com"));
    }

    [Fact]
    public void Should_Accept_When_Address_Is_Exactly_254_Characters()
    {
        Assert.True(Email.IsEmail(AddressOfLength(254)));
    }

    [Fact]
    public void Should_Reject_When_Address_Is_Longer_Than_254_Characters()
    {
        Assert.False(Email.IsEmail(AddressOfLength(255)));
    }

    [Fact]
    public void Should_Throw_When_Created_From_An_Invalid_Address()
    {
        Assert.Throws<ArgumentException>(() => Email.FromString("x y someone@example.com"));
    }

    private static string AddressOfLength(int length)
    {
        const string domain = "@example.com";
        return new string('a', length - domain.Length) + domain;
    }
}
