using IdHelpers = AnimeFeedManager.Features.Common.IdHelpers;

namespace AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

/// <summary>The non-blank <c>ImagePath</c> values of a season's library.</summary>
public delegate Task<Result<ImmutableArray<string>, StorageError>> SeasonCoversGetter(SeriesSeason season,
    CancellationToken token = default);

public static class SeasonCovers
{
    extension(ITableClientFactory clientFactory)
    {
        public SeasonCoversGetter TableStorageSeasonCoversGetter =>
            (season, token) => clientFactory.GetClient<AnimeInfoStorage>()
                .Bind(client => client.GetCovers(season, token));
    }

    extension(TableClient tableClient)
    {
        private Task<Result<ImmutableArray<string>, StorageError>> GetCovers(SeriesSeason season,
            CancellationToken token)
        {
            var partitionKey = IdHelpers.GenerateAnimePartitionKey(season.Season, season.Year);
            return tableClient.ExecuteQuery<AnimeInfoStorage>(
                    series => series.PartitionKey == partitionKey,
                    token,
                    [nameof(AnimeInfoStorage.ImagePath)])
                .Map(series => series
                    .Select(s => s.ImagePath)
                    .OfType<string>()
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .ToImmutableArray())
                .WithOperationName(nameof(GetCovers))
                .WithLogProperty(Telemetry.SeriesSeasonTag, partitionKey);
        }
    }
}
