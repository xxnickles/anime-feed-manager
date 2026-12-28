using AnimeFeedManager.Features.Tv.FeedManager.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.FeedManager.Queries;

public static class BoundSeriesQuery
{
    /// <summary>Ids of the season's series that have a nyaa binding, tracked or not.</summary>
    public static Task<Result<ImmutableHashSet<string>, StorageError>> GetBoundSeriesIds(
        SeriesSeason season,
        SeasonNyaaBindings bindingsGetter,
        CancellationToken token) =>
        bindingsGetter(season, token)
            .Map(bindings => bindings.Select(binding => binding.RowKey ?? string.Empty).ToImmutableHashSet())
            .WithOperationName(nameof(GetBoundSeriesIds));
}
