using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.Seasons.UpdateProcess;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Events;

namespace AnimeFeedManager.Features.Tests.Tv.Artwork;

public class FeaturedArtworkRequestTests
{
    [Fact]
    public async Task Should_Queue_Request_For_Featured_Season_When_One_Is_Set()
    {
        var sent = new List<DomainMessage>();

        var result = await FeaturedArtworkRequest.ForFeaturedSeason(
            SeasonGetter(new CurrentLatestSeason(Stored("fall", 2026))), Recording(sent),
            TestContext.Current.CancellationToken);

        var expected = new SeriesSeason(Season.Fall(), Year.FromNumber(2026), IsLatest: true);
        result.AssertOnSuccess(season => Assert.Equal(expected, season));
        var request = Assert.IsType<FeaturedArtworkRequested>(Assert.Single(sent));
        Assert.Equal(expected, request.Season);
    }

    [Fact]
    public async Task Should_Fail_Without_Sending_When_No_Season_Is_Stored()
    {
        var sent = new List<DomainMessage>();

        var result = await FeaturedArtworkRequest.ForFeaturedSeason(SeasonGetter(new NoMatch()), Recording(sent),
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<NoLatestSeason>(error.Value));
        Assert.Empty(sent);
    }

    [Fact]
    public async Task Should_Fail_When_Request_Cannot_Be_Queued()
    {
        DomainCollectionSender failing = (messages, _) => Task.FromResult<Result<Unit, DeliveryError>>(
            new DeliveryError.NotDelivered([..messages], new InvalidOperationException("forced failure")));

        var result = await FeaturedArtworkRequest.ForFeaturedSeason(
            SeasonGetter(new CurrentLatestSeason(Stored("fall", 2026))), failing,
            TestContext.Current.CancellationToken);

        result.AssertOnError(error => Assert.IsType<DeliveryError.NotDelivered>(error.Value));
    }

    #region Test Helpers

    private static SeasonStorage Stored(string season, int year) => new() {Season = season, Year = year, Latest = true};

    private static LatestSeasonGetter SeasonGetter(LatestSeasonRead read) =>
        _ => Task.FromResult(Result<LatestSeasonRead, StorageError>.Success(read));

    private static DomainCollectionSender Recording(List<DomainMessage> sent) => (messages, _) =>
    {
        sent.AddRange(messages);
        return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
    };

    #endregion
}
