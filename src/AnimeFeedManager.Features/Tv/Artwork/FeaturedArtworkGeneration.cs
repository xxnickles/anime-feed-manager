using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.Artwork;

public static class FeaturedArtworkGeneration
{
    public const int MaxCovers = 24;

    /// <summary>Stores a shuffled sample of up to <see cref="MaxCovers"/> distinct covers from the season library.</summary>
    public static Task<Result<FeaturedArtwork, StorageError>> Generate(
        SeriesSeason season,
        SeasonCoversGetter coversGetter,
        FeaturedArtworkUpdater updater,
        Random random,
        DateTimeOffset now,
        CancellationToken token) =>
        coversGetter(season, token)
            .Map(covers => new FeaturedArtwork(season, now, Sample(covers, random)))
            .Bind(artwork => updater(artwork, token).Map(_ => artwork));

    internal static ImmutableArray<string> Sample(ImmutableArray<string> covers, Random random)
    {
        var distinct = covers.Distinct(StringComparer.Ordinal).ToArray();
        random.Shuffle(distinct);
        return [..distinct.Take(MaxCovers)];
    }
}
