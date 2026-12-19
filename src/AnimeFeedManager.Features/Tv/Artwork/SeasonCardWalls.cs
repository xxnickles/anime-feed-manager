using AnimeFeedManager.Features.Images;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.Artwork;

/// <summary>The Seasons page poster slots by season name; a season without slots keeps its default art.</summary>
public sealed record SeasonCardWalls(ImmutableDictionary<Season, ImmutableArray<Uri>> Walls)
{
    public const int SlotCount = 12;

    public static readonly SeasonCardWalls Empty = new(ImmutableDictionary<Season, ImmutableArray<Uri>>.Empty);

    /// <summary>Empty when the season has no wall.</summary>
    public ImmutableArray<Uri> For(Season season) => Walls.GetValueOrDefault(season, []);

    /// <summary>Cycles each season's covers into <see cref="SlotCount"/> slots resolved against the blob service root; seasons without covers are left out.</summary>
    public static SeasonCardWalls From(SeasonCardArtwork artwork, Uri blobServiceUri) =>
        new(artwork.Seasons
            .Where(entry => !entry.Covers.IsEmpty)
            .ToImmutableDictionary(
                entry => entry.Season.Season,
                entry => CoverSampling.Fill([..entry.Covers.Select(blobServiceUri.ResolveImagePath)], SlotCount)));
}

public static class SeasonCardWallQueries
{
    extension(SeasonCardArtworkGetter getter)
    {
        /// <summary>No stored artwork yet reads as <see cref="SeasonCardWalls.Empty"/>.</summary>
        public Task<Result<SeasonCardWalls, StorageError>> GetSeasonCardWalls(Uri blobServiceUri,
            CancellationToken token) =>
            getter(token)
                .Map(artwork => SeasonCardWalls.From(artwork, blobServiceUri))
                .BindOnErrorWhen(_ => SeasonCardWalls.Empty, error => error is StorageError.NotFound);
    }
}
