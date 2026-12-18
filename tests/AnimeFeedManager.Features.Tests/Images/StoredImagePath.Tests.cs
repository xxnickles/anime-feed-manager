using AnimeFeedManager.Features.Images;

namespace AnimeFeedManager.Features.Tests.Images;

public class StoredImagePathTests
{
    [Theory]
    [InlineData("http://127.0.0.1:10000/devstoreaccount1")]
    [InlineData("http://127.0.0.1:10000/devstoreaccount1/")]
    public void Should_Resolve_Under_The_Blob_Root_When_Root_Has_Or_Lacks_Trailing_Slash(string root)
    {
        var uri = new Uri(root).ResolveImagePath("images/a.jpg");

        Assert.Equal("http://127.0.0.1:10000/devstoreaccount1/images/a.jpg", uri.AbsoluteUri);
    }
}
