namespace AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

public delegate Task<Result<Unit, StorageError>> FeaturedArtworkUpdater(FeaturedArtwork artwork,
    CancellationToken token = default);

/// <summary>Fails with <see cref="StorageError.NotFound"/> before the first generation.</summary>
public delegate Task<Result<FeaturedArtwork, StorageError>> FeaturedArtworkGetter(CancellationToken token = default);

public static class FeaturedArtworkStore
{
    extension(ITableClientFactory clientFactory)
    {
        public FeaturedArtworkUpdater TableStorageFeaturedArtworkUpdater =>
            (artwork, token) => clientFactory.GetClient<FeaturedArtworkStorage>()
                .Bind(client => client.UpsertArtwork(artwork, token));

        public FeaturedArtworkGetter TableStorageFeaturedArtworkGetter =>
            token => clientFactory.GetClient<FeaturedArtworkStorage>()
                .Bind(client => client.GetArtwork(token));
    }

    extension(TableClient tableClient)
    {
        private Task<Result<Unit, StorageError>> UpsertArtwork(FeaturedArtwork artwork, CancellationToken token) =>
            tableClient.TryExecute<FeaturedArtworkStorage>(client => client.UpsertEntityAsync(
                    new FeaturedArtworkStorage
                    {
                        Payload = JsonSerializer.Serialize(artwork, TvJsonContext.Default.FeaturedArtwork)
                    }, TableUpdateMode.Replace, token))
                .WithDefaultMap()
                .WithOperationName(nameof(UpsertArtwork));

        private Task<Result<FeaturedArtwork, StorageError>> GetArtwork(CancellationToken token) =>
            tableClient.TryExecute<FeaturedArtworkStorage>(client =>
                    client.GetEntityAsync<FeaturedArtworkStorage>(FeaturedArtworkStorage.Partition,
                        FeaturedArtworkStorage.Key, cancellationToken: token))
                .Bind(response => Deserialize(response.Value.Payload))
                .WithOperationName(nameof(GetArtwork));
    }

    private static Result<FeaturedArtwork, StorageError> Deserialize(string? payload)
    {
        try
        {
            return JsonSerializer.Deserialize(payload ?? string.Empty, TvJsonContext.Default.FeaturedArtwork)
                is { } artwork
                ? artwork
                : new StorageError.UnreadablePayload(typeof(FeaturedArtwork), null);
        }
        catch (JsonException e)
        {
            return new StorageError.UnreadablePayload(typeof(FeaturedArtwork), e);
        }
    }
}
