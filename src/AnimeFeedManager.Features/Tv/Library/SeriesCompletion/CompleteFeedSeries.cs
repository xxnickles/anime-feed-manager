using AnimeFeedManager.Features.Tv.FeedManager.Events;
using AnimeFeedManager.Features.Tv.Library.Management;
using IdHelpers = AnimeFeedManager.Features.Common.IdHelpers;

namespace AnimeFeedManager.Features.Tv.Library.SeriesCompletion;

[Widens]
public partial union SeriesCompletionError(UnreadableMessage, StorageError);

public static class CompleteFeedSeries
{
    /// <summary>Marks one series Completed; a series already Completed is not written, so redelivery is harmless.</summary>
    public static Task<Result<Unit, SeriesCompletionError>> Complete(
        string seriesId,
        TvSeriesGetter seriesGetter,
        TvSeriesStorageUpdater storageUpdater,
        CancellationToken token) =>
        IdHelpers.SeriesSeasonFromId(seriesId)
            .MapError(SeriesCompletionError (fields) => new UnreadableMessage(typeof(NyaaFeedCompleted), fields.Errors))
            .Bind(season => Series.UpdateStatus(
                seriesId, season, SeriesStatus.Completed(), seriesGetter, storageUpdater, token))
            .WithOperationName(nameof(CompleteFeedSeries))
            .WithLogProperty(Telemetry.SeriesIdTag, seriesId);
}
