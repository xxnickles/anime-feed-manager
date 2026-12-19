namespace AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

public delegate Task<Result<Unit, StorageError>> SeasonCardArtworkUpdater(SeasonCardArtwork artwork,
    CancellationToken token = default);

/// <summary>Fails with <see cref="StorageError.NotFound"/> before the first generation.</summary>
public delegate Task<Result<SeasonCardArtwork, StorageError>> SeasonCardArtworkGetter(
    CancellationToken token = default);

public static class SeasonCardArtworkStore
{
    extension(ITableClientFactory clientFactory)
    {
        public SeasonCardArtworkUpdater TableStorageSeasonCardArtworkUpdater =>
            (artwork, token) => clientFactory.GetClient<SeasonCardArtworkStorage>()
                .Bind(client => client.UpsertSeasonCardArtwork(artwork, token));

        public SeasonCardArtworkGetter TableStorageSeasonCardArtworkGetter =>
            token => clientFactory.GetClient<SeasonCardArtworkStorage>()
                .Bind(client => client.GetSeasonCardArtwork(token));
    }

    extension(TableClient tableClient)
    {
        private Task<Result<Unit, StorageError>> UpsertSeasonCardArtwork(SeasonCardArtwork artwork,
            CancellationToken token) =>
            tableClient.TryExecute<SeasonCardArtworkStorage>(client => client.UpsertEntityAsync(
                    new SeasonCardArtworkStorage
                    {
                        Payload = JsonSerializer.Serialize(artwork, TvJsonContext.Default.SeasonCardArtwork)
                    }, TableUpdateMode.Replace, token))
                .WithDefaultMap()
                .WithOperationName(nameof(UpsertSeasonCardArtwork));

        private Task<Result<SeasonCardArtwork, StorageError>> GetSeasonCardArtwork(CancellationToken token) =>
            tableClient.TryExecute<SeasonCardArtworkStorage>(client =>
                    client.GetEntityAsync<SeasonCardArtworkStorage>(SeasonCardArtworkStorage.Partition,
                        SeasonCardArtworkStorage.Key, cancellationToken: token))
                .Bind(response => Deserialize(response.Value.Payload))
                .WithOperationName(nameof(GetSeasonCardArtwork));
    }

    private static Result<SeasonCardArtwork, StorageError> Deserialize(string? payload)
    {
        try
        {
            return JsonSerializer.Deserialize(payload ?? string.Empty, TvJsonContext.Default.SeasonCardArtwork)
                is { } artwork
                ? artwork
                : new StorageError.UnreadablePayload(typeof(SeasonCardArtwork), null);
        }
        catch (JsonException e)
        {
            return new StorageError.UnreadablePayload(typeof(SeasonCardArtwork), e);
        }
    }
}
