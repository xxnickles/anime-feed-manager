using AnimeFeedManager.Features.Common.Storage;

namespace AnimeFeedManager.Features.Tv.Artwork.Storage;

/// <param name="Covers">Distinct library <c>ImagePath</c> values, relative to the blob service root.</param>
public sealed record FeaturedArtwork(SeriesSeason Season, DateTimeOffset GeneratedAt, ImmutableArray<string> Covers);

/// <summary>The latest featured-season artwork sample; <see cref="JsonStorage.Payload"/> is a <see cref="FeaturedArtwork"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.JsonStorage)]
public sealed class FeaturedArtworkStorage : JsonStorage
{
    public const string Partition = "featured-artwork";
    public const string Key = "latest";

    public override string PartitionKey { get; set; } = Partition;
    public override string RowKey { get; set; } = Key;
}
