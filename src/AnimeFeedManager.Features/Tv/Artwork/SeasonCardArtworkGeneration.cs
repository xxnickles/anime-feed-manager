using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.Artwork;

[Widens]
public partial union SeasonCardArtworkError(StorageError, DeliveryError);

public static class SeasonCardArtworkGeneration
{
    public const int CoversPerSeason = 8;

    /// <summary>Stores up to <see cref="CoversPerSeason"/> shuffled distinct covers from the latest year of each season name; admins get the outcome as a toast and in the event history.</summary>
    public static Task<Result<SeasonCardArtwork, SeasonCardArtworkError>> Generate(
        AllSeasonsGetter seasonsGetter,
        SeasonCoversGetter coversGetter,
        SeasonCardArtworkUpdater updater,
        DomainCollectionSender domainPostman,
        Random random,
        DateTimeOffset now,
        CancellationToken token) =>
        seasonsGetter(token)
            .Bind(seasons => ReadCovers(LatestPerSeason(seasons), coversGetter, token))
            .Map(reads => new SeasonCardArtwork(now, [
                ..reads.Select(read => new SeasonCardCovers(read.Season,
                    CoverSampling.Sample(read.Covers, CoversPerSeason, random)))
            ]))
            .Bind(artwork => updater(artwork, token).Map(_ => artwork))
            .MapError(error => (SeasonCardArtworkError)error)
            .Bind(artwork => domainPostman([AdminEvent(EventType.Completed, Generated(artwork).AsEventPayload())], token)
                .Map(_ => artwork))
            .SendOnError(domainPostman,
                [AdminEvent(EventType.Error, new SeasonCardArtworkFailed().AsEventPayload())], token)
            .WithOperationName(nameof(Generate));

    /// <summary>The newest year of each season name, in season order.</summary>
    internal static ImmutableArray<SeriesSeason> LatestPerSeason(ImmutableArray<SeriesSeason> seasons) =>
    [
        ..seasons
            .GroupBy(season => season.Season)
            .Select(group => group.MaxBy(season => season.Year)!)
            .Select(season => new SeriesSeason(season.Season, season.Year))
            .OrderBy(season => season.Season)
    ];

    // Sampling stays after WhenAll: a seeded Random is not thread-safe.
    private static async Task<Result<ImmutableArray<SeasonCoversRead>, StorageError>> ReadCovers(
        ImmutableArray<SeriesSeason> seasons,
        SeasonCoversGetter coversGetter,
        CancellationToken token) =>
        (await Task.WhenAll(seasons.Select(season => coversGetter(season, token)
            .Map(covers => new SeasonCoversRead(season, covers)))))
        .CollectAll(reads => reads.ToImmutableArray(),
            StorageError (errors) => new StorageError.BatchFailed("Some seasons' covers could not be read", errors));

    private static SeasonCardArtworkGenerated Generated(SeasonCardArtwork artwork) =>
        new([..artwork.Seasons.Where(entry => !entry.Covers.IsEmpty).Select(entry => entry.Season)],
            [..artwork.Seasons.Where(entry => entry.Covers.IsEmpty).Select(entry => entry.Season)]);

    private static SystemEvent AdminEvent(EventType type, EventPayload payload) =>
        new(TargetConsumer.Admin(), EventTarget.Both, type, payload);

    private sealed record SeasonCoversRead(SeriesSeason Season, ImmutableArray<string> Covers);
}
