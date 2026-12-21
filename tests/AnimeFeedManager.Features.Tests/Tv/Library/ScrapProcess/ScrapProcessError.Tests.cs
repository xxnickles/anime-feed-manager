using AnimeFeedManager.Features.Tv.Library.ScrapProcess;

namespace AnimeFeedManager.Features.Tests.Tv.Library.ScrapProcess;

public class ScrapProcessErrorTests
{
    [Fact]
    public void Should_Hold_The_Inner_Case_When_A_Consumed_Union_Is_Widened()
    {
        var notFound = new StorageError.NotFound(typeof(string));

        var result = Result<int, TvScrapError>.Failure(notFound)
            .MapError(ScrapProcessError.Widen);

        result.AssertOnError(error => Assert.Equal(notFound, error.Value));
    }
}
