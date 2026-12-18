using IdHelpers = AnimeFeedManager.Features.Common.IdHelpers;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.Artwork;

[Widens]
public partial union FeaturedArtworkError(StorageError, DeliveryError);

public static class FeaturedArtworkGeneration
{
    public const int MaxCovers = 24;

    /// <summary>Stores a shuffled sample of up to <see cref="MaxCovers"/> distinct covers from the season library; admins get the outcome as a toast and in the event history.</summary>
    public static Task<Result<FeaturedArtwork, FeaturedArtworkError>> Generate(
        SeriesSeason season,
        SeasonCoversGetter coversGetter,
        FeaturedArtworkUpdater updater,
        DomainCollectionSender domainPostman,
        Random random,
        DateTimeOffset now,
        CancellationToken token) =>
        coversGetter(season, token)
            .Map(covers => new FeaturedArtwork(season, now, Sample(covers, random)))
            .Bind(artwork => updater(artwork, token).Map(_ => artwork))
            .MapError(error => (FeaturedArtworkError)error)
            .Bind(artwork => domainPostman([AdminEvent(EventType.Completed,
                    new FeaturedArtworkGenerated(season, artwork.Covers.Length).AsEventPayload())], token)
                .Map(_ => artwork))
            .SendOnError(domainPostman,
                [AdminEvent(EventType.Error, new FeaturedArtworkFailed(season).AsEventPayload())], token)
            .WithOperationName(nameof(Generate))
            .WithLogProperty(Telemetry.SeriesSeasonTag, IdHelpers.GenerateAnimePartitionKey(season.Season, season.Year));

    internal static ImmutableArray<string> Sample(ImmutableArray<string> covers, Random random)
    {
        var distinct = covers.Distinct(StringComparer.Ordinal).ToArray();
        random.Shuffle(distinct);
        return [..distinct.Take(MaxCovers)];
    }

    private static SystemEvent AdminEvent(EventType type, EventPayload payload) =>
        new(TargetConsumer.Admin(), EventTarget.Both, type, payload);
}
