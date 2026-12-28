using AnimeFeedManager.Features.Tv.FeedManager.Completion;
using AnimeFeedManager.Features.Tv.FeedManager.Events;
using AnimeFeedManager.Features.Tv.FeedManager.Storage;
using AnimeFeedManager.Features.Tv.FeedManager.Storage.Stores;
using AnimeFeedManager.Features.Tv.Library.Management;
using IdHelpers = AnimeFeedManager.Features.Common.IdHelpers;

namespace AnimeFeedManager.Features.Tv.FeedManager.Tracking;

/// <param name="Bound">False when the series has no binding, so only the library changed.</param>
public sealed record SeriesCompleted(bool Bound);

/// <param name="CountCleared">The catalog had already reached the binding's episode count, so the count was dropped.</param>
public sealed record SeriesRetracked(bool CountCleared);

[Widens]
public partial union RetrackError(ValidationError, StorageError, DeliveryError);

public static class SeriesTracking
{
    // Both write the binding before the library and are safe to repeat after a partial failure.

    /// <summary>Stops the series' feed at once, when it has one, and marks the series Completed.</summary>
    public static Task<Result<SeriesCompleted, StorageRequestError>> Complete(
        string seriesId,
        ITableClientFactory clientFactory,
        DateTimeOffset now,
        CancellationToken token) =>
        IdHelpers.SeriesSeasonFromId(seriesId)
            .MapError(StorageRequestError.Widen)
            .Bind(season => StopFeed(seriesId, season, clientFactory, now, token)
                .Bind(completed => UpdateStatus(seriesId, season, SeriesStatus.Completed(), clientFactory, token)
                    .Map(_ => completed)))
            .WithOperationName(nameof(Complete))
            .WithLogProperty(Telemetry.SeriesIdTag, seriesId);

    /// <summary>Reopens a completed series' feed, marks the series Ongoing and queues a backfill; fails with <see cref="StorageError.NotFound"/> when it has no binding.</summary>
    public static Task<Result<SeriesRetracked, RetrackError>> Retrack(
        string seriesId,
        ITableClientFactory clientFactory,
        DomainCollectionSender domainPostman,
        CancellationToken token) =>
        IdHelpers.SeriesSeasonFromId(seriesId)
            .MapError(RetrackError.Widen)
            .Bind(season => ReopenFeed(seriesId, season, clientFactory, token)
                .Bind(retracked => UpdateStatus(seriesId, season, SeriesStatus.Ongoing(), clientFactory, token)
                    .Map(_ => retracked)))
            .Bind(retracked => domainPostman([new BackfillNyaaSeries(seriesId)], token).Map(_ => retracked))
            .WithOperationName(nameof(Retrack))
            .WithLogProperty(Telemetry.SeriesIdTag, seriesId);

    /// <summary>An existing completion stamp is kept.</summary>
    internal static NyaaBindingStorage Stopped(NyaaBindingStorage binding, DateTimeOffset now)
    {
        binding.Tracking = false;
        binding.CompletedAt ??= now;
        return binding;
    }

    /// <summary>Drops an episode count the catalog already reaches: settlement would complete the series again on its next run.</summary>
    internal static (NyaaBindingStorage Binding, SeriesRetracked Outcome) Reopened(
        NyaaBindingStorage binding,
        IReadOnlyCollection<NyaaCatalogStorage> catalog)
    {
        var reached = NyaaCompletion.Evaluate(
            SeriesBroadcast.ToExpectedEpisodes(binding.Episodes), binding.Premiere, null, catalog) is FeedCompleted;

        binding.Tracking = true;
        binding.CompletedAt = null;
        if (reached) binding.Episodes = null;
        return (binding, new SeriesRetracked(reached));
    }

    private static Task<Result<SeriesCompleted, StorageError>> StopFeed(
        string seriesId,
        SeriesSeason season,
        ITableClientFactory clientFactory,
        DateTimeOffset now,
        CancellationToken token) =>
        OptimisticConcurrency.UntilWritten(
                attemptToken => clientFactory.TableStorageNyaaBindingGetter(seriesId, season, attemptToken)
                    .Bind(binding => clientFactory.TableStorageNyaaBindingUpdater(Stopped(binding, now), attemptToken)),
                token,
                error => error is StorageError.Conflict)
            .Map(_ => new SeriesCompleted(true))
            .BindOnErrorWhen(_ => new SeriesCompleted(false), error => error is StorageError.NotFound);

    private static Task<Result<SeriesRetracked, StorageError>> ReopenFeed(
        string seriesId,
        SeriesSeason season,
        ITableClientFactory clientFactory,
        CancellationToken token) =>
        OptimisticConcurrency.UntilWritten(
            attemptToken => clientFactory.TableStorageNyaaBindingGetter(seriesId, season, attemptToken)
                .Bind(binding => clientFactory.TableStorageNyaaCatalogGetter(seriesId, attemptToken)
                    .Map(catalog => Reopened(binding, catalog)))
                .Bind(reopened => clientFactory.TableStorageNyaaBindingUpdater(reopened.Binding, attemptToken)
                    .Map(_ => reopened.Outcome)),
            token,
            error => error is StorageError.Conflict);

    private static Task<Result<Unit, StorageError>> UpdateStatus(
        string seriesId,
        SeriesSeason season,
        SeriesStatus status,
        ITableClientFactory clientFactory,
        CancellationToken token) =>
        Series.UpdateStatus(seriesId, season, status,
            clientFactory.TableStorageTvSeriesGetter, clientFactory.TableStorageTvSeriesUpdater, token);
}
