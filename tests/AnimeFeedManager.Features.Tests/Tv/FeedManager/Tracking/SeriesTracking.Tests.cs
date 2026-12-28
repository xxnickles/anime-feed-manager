using AnimeFeedManager.Features.Tv.FeedManager.Settlement;
using AnimeFeedManager.Features.Tv.FeedManager.Storage;
using AnimeFeedManager.Features.Tv.FeedManager.Tracking;

namespace AnimeFeedManager.Features.Tests.Tv.FeedManager.Tracking;

public class SeriesTrackingTests
{
    private static readonly DateTimeOffset Premiere = new(2026, 10, 2, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 6, 0, 0, TimeSpan.Zero);

    #region Stopped Tests

    [Fact]
    public void Should_Untrack_And_Stamp_When_Binding_Is_Open()
    {
        var result = SeriesTracking.Stopped(Binding(), Now);

        Assert.False(result.Tracking);
        Assert.Equal(Now, result.CompletedAt);
    }

    [Fact]
    public void Should_Keep_The_Stamp_When_Binding_Was_Already_Completed()
    {
        var completedAt = Now.AddDays(-3);

        var result = SeriesTracking.Stopped(Binding(completedAt: completedAt), Now);

        Assert.False(result.Tracking);
        Assert.Equal(completedAt, result.CompletedAt);
    }

    #endregion

    #region Reopened Tests

    [Fact]
    public void Should_Track_And_Keep_The_Count_When_Catalog_Is_Below_It()
    {
        var (binding, outcome) = SeriesTracking.Reopened(Retired(episodes: 3), Regulars(2));

        Assert.True(binding.Tracking);
        Assert.Null(binding.CompletedAt);
        Assert.Equal(3, binding.Episodes);
        Assert.False(outcome.CountCleared);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Should_Clear_The_Count_When_Catalog_Reaches_It(int catalogued)
    {
        var (binding, outcome) = SeriesTracking.Reopened(Retired(episodes: 3), Regulars(catalogued));

        Assert.True(binding.Tracking);
        Assert.Null(binding.Episodes);
        Assert.True(outcome.CountCleared);
    }

    [Fact]
    public void Should_Not_Be_Picked_By_Settlement_When_Reopened_With_A_Reached_Count()
    {
        var (binding, _) = SeriesTracking.Reopened(Retired(episodes: 3), Regulars(3));

        Assert.Empty(SettleNyaaFeeds.ToComplete([binding]));
        Assert.Empty(SettleNyaaFeeds.ToRetire([binding], Now));
    }

    [Fact]
    public void Should_Leave_The_Binding_Unchanged_When_Reopened_Twice()
    {
        var (first, _) = SeriesTracking.Reopened(Retired(episodes: 3), Regulars(3));

        var (second, outcome) = SeriesTracking.Reopened(first, Regulars(3));

        Assert.True(second.Tracking);
        Assert.Null(second.CompletedAt);
        Assert.Null(second.Episodes);
        Assert.False(outcome.CountCleared);
    }

    #endregion

    #region Test Helpers

    private static NyaaBindingStorage Retired(int? episodes) =>
        Binding(tracking: false, episodes: episodes, completedAt: Now.AddDays(-30));

    private static NyaaBindingStorage Binding(
        bool tracking = true,
        int? episodes = 12,
        DateTimeOffset? completedAt = null) =>
        new()
        {
            PartitionKey = "2026-fall",
            RowKey = "2026_fall_series",
            Tracking = tracking,
            Episodes = episodes,
            Premiere = Premiere,
            CompletedAt = completedAt
        };

    private static NyaaCatalogStorage[] Regulars(int count) =>
    [
        .. Enumerable.Range(1, count).Select(episode => new NyaaCatalogStorage
        {
            EpisodeNumber = episode,
            Published = Premiere.AddDays(7 * episode)
        })
    ];

    #endregion
}
