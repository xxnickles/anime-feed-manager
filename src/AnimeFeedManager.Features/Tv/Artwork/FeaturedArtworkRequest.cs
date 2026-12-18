using AnimeFeedManager.Features.Seasons.Queries;
using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Events;

namespace AnimeFeedManager.Features.Tv.Artwork;

[Widens<LatestSeasonError>]
public partial union FeaturedArtworkRequestError(StorageError, NoLatestSeason, DeliveryError);

public static class FeaturedArtworkRequest
{
    /// <summary>Queues artwork generation for the current featured season.</summary>
    public static Task<Result<SeriesSeason, FeaturedArtworkRequestError>> ForFeaturedSeason(
        LatestSeasonGetter seasonGetter,
        DomainCollectionSender domainPostman,
        CancellationToken token) =>
        SeasonQueries.GetLatestSeason(seasonGetter, token)
            .MapError(error => (FeaturedArtworkRequestError)error)
            .Bind(season => domainPostman([new FeaturedArtworkRequested(season)], token).Map(_ => season));
}
