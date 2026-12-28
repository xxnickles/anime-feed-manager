using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Tv.Library.Management;
using AnimeFeedManager.Features.Tv.Library.Storage;

namespace AnimeFeedManager.Features.Tests.Tv.Library.Management;

public class SeriesTests
{
    private static readonly SeriesSeason Fall = new(Season.Fall(), Year.FromNumber(2026));

    [Theory]
    [InlineData(SeriesStatus.OngoingValue, SeriesStatus.CompletedValue, 1)]
    [InlineData(SeriesStatus.CompletedValue, SeriesStatus.OngoingValue, 1)]
    [InlineData(SeriesStatus.CompletedValue, SeriesStatus.CompletedValue, 0)]
    public async Task Should_Write_Only_When_Status_Changes(string stored, string requested, int expectedWrites)
    {
        var series = new AnimeInfoStorage {RowKey = "2026_fall_series", Status = stored};
        var writes = 0;

        var result = await Series.UpdateStatus(
            "2026_fall_series",
            Fall,
            (SeriesStatus) requested,
            (_, _, _) => Task.FromResult(Result<AnimeInfoStorage, StorageError>.Success(series)),
            (_, _) =>
            {
                writes++;
                return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
            },
            TestContext.Current.CancellationToken);

        Assert.True(result.MatchToValue(_ => true, _ => false));
        Assert.Equal(expectedWrites, writes);
        Assert.Equal(requested, series.Status);
    }
}
