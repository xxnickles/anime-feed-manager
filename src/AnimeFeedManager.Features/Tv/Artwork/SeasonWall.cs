using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.Artwork;

/// <summary>The auth-page poster slots; empty when there are no covers to show.</summary>
public sealed record SeasonWall(ImmutableArray<Uri> Slots)
{
    public const int SlotCount = 24;

    public static readonly SeasonWall Empty = new([]);

    public bool IsEmpty => Slots.IsEmpty;

    /// <summary>Cycles the covers into <see cref="SlotCount"/> slots resolved against the blob service root.</summary>
    public static SeasonWall From(FeaturedArtwork artwork, Uri blobServiceUri)
    {
        if (artwork.Covers.IsEmpty)
            return Empty;

        var root = blobServiceUri.AbsoluteUri.EndsWith('/') ? blobServiceUri : new Uri(blobServiceUri.AbsoluteUri + "/");
        return new SeasonWall([
            ..Enumerable.Range(0, SlotCount)
                .Select(slot => new Uri(root, artwork.Covers[slot % artwork.Covers.Length]))
        ]);
    }
}

public static class SeasonWallQueries
{
    extension(FeaturedArtworkGetter getter)
    {
        /// <summary>No stored artwork yet reads as <see cref="SeasonWall.Empty"/>.</summary>
        public Task<Result<SeasonWall, StorageError>> GetSeasonWall(Uri blobServiceUri, CancellationToken token) =>
            getter(token)
                .Map(artwork => SeasonWall.From(artwork, blobServiceUri))
                .BindOnErrorWhen(_ => SeasonWall.Empty, error => error is StorageError.NotFound);
    }
}
