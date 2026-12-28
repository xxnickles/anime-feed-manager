namespace AnimeFeedManager.Features.Tv.Library.Management;

public static class Series
{
    /// <summary>Sets the episode count until the next import that carries one from the provider.</summary>
    public static Task<Result<Unit, StorageError>> UpdateExpectedEpisodes(
        string seriesId,
        SeriesSeason seriesSeason,
        int episodes,
        TvSeriesGetter seriesGetter,
        TvSeriesStorageUpdater storageUpdater,
        CancellationToken token = default) => OptimisticConcurrency.UntilWritten(
        attemptToken => seriesGetter(seriesId, seriesSeason, attemptToken)
            .Map(series =>
            {
                series.Episodes = episodes;
                return series;
            })
            .Bind(series => storageUpdater(series, attemptToken)),
        token,
        error => error is StorageError.Conflict);

    /// <summary>Sets the status; a series already in it is not written.</summary>
    public static Task<Result<Unit, StorageError>> UpdateStatus(
        string seriesId,
        SeriesSeason seriesSeason,
        SeriesStatus status,
        TvSeriesGetter seriesGetter,
        TvSeriesStorageUpdater storageUpdater,
        CancellationToken token = default) => OptimisticConcurrency.UntilWritten(
        attemptToken => seriesGetter(seriesId, seriesSeason, attemptToken)
            .Bind(series =>
            {
                if (series.Status == status.ToString())
                    return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));

                series.Status = status;
                return storageUpdater(series, attemptToken);
            }),
        token,
        error => error is StorageError.Conflict);

    public static Task<Result<Unit, StorageError>> DeleteSeries(
        string seriesId,
        SeriesSeason seriesSeason,
        TvSeriesRemover seriesRemover,
        CancellationToken token) => seriesRemover(seriesId, seriesSeason, token);
}