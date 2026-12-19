using AnimeFeedManager.Features.Common.Storage;

namespace AnimeFeedManager.Features.Tv.Artwork.Storage;

/// <param name="Covers">Distinct library <c>ImagePath</c> values, relative to the blob service root.</param>
public sealed record SeasonCardCovers(SeriesSeason Season, ImmutableArray<string> Covers);

/// <param name="Seasons">The latest year of each season name that has one.</param>
public sealed record SeasonCardArtwork(DateTimeOffset GeneratedAt, ImmutableArray<SeasonCardCovers> Seasons);

/// <summary>The Seasons page card artwork sample; <see cref="JsonStorage.Payload"/> is a <see cref="SeasonCardArtwork"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.JsonStorage)]
public sealed class SeasonCardArtworkStorage : JsonStorage
{
    public const string Partition = "season-card-artwork";
    public const string Key = "latest";

    public override string PartitionKey { get; set; } = Partition;
    public override string RowKey { get; set; } = Key;
}
