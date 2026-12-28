using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.Tv.FeedManager.Tracking;
using AnimeFeedManager.Features.Tv.Library.Queries;
using AnimeFeedManager.Features.Tv.Library.Storage.Stores;
using AnimeFeedManager.Features.Tv.Subscriptions.Storage.Stores;
using AnimeFeedManager.Web.BlazorComponents.Toast;
using AnimeFeedManager.Web.Features.Tv.Controls;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Components;

namespace AnimeFeedManager.Web.Features.Tv.Endpoints;

internal static class TrackingHandlers
{
    private static readonly ActivitySource Source = new(Telemetry.WebTvSource);

    internal static async Task<RazorComponentResult> Complete(
        [FromForm] TvSeriesActionViewModel viewModel,
        [FromServices] ITableClientFactory clientFactory,
        [FromServices] BlobServiceClient blobServiceClient,
        [FromServices] ILogger<SeriesCompleter> logger,
        HttpContext context,
        CancellationToken token)
    {
        using var activity = Source.StartActivity(TvTelemetry.CompleteSeriesSpan);
        return await Validate(viewModel)
            .MapError(TrackingActionError.Widen)
            .Bind(model => SeriesTracking.Complete(model.SeriesId, clientFactory, DateTimeOffset.UtcNow, token))
            .Bind(completed => ReadCard(viewModel.SeriesId, clientFactory, blobServiceClient.Uri, context, token)
                .Map(card => (Card: card, completed.Bound)))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                result =>
                [
                    TvCard.AsRenderFragment(result.Card, result.Bound),
                    Notifications.CreateNotificationToast("Mark as completed",
                        Notifications.TextBody($"{result.Card.TvSeries.Title} is completed"))
                ],
                error => error.ToContent(), "Mark as completed");
    }

    internal static async Task<RazorComponentResult> Retrack(
        [FromForm] TvSeriesActionViewModel viewModel,
        [FromServices] ITableClientFactory clientFactory,
        [FromServices] BlobServiceClient blobServiceClient,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<SeriesRetracker> logger,
        HttpContext context,
        CancellationToken token)
    {
        using var activity = Source.StartActivity(TvTelemetry.RetrackSeriesSpan);
        return await Validate(viewModel)
            .MapError(TrackingActionError.Widen)
            .Bind(model => SeriesTracking.Retrack(model.SeriesId, clientFactory, domainPostman.SendMessages, token))
            .Bind(retracked => ReadCard(viewModel.SeriesId, clientFactory, blobServiceClient.Uri, context, token)
                .Map(card => (Card: card, Retracked: retracked)))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentResult(
                result =>
                [
                    TvCard.AsRenderFragment(result.Card, bound: true),
                    RetrackedToast(result.Card.TvSeries.Title, result.Retracked)
                ],
                error => error.ToContent(), "Re-track");
    }

    private static Task<Result<UserTvSeries, SeriesForUserError>> ReadCard(
        string seriesId,
        ITableClientFactory clientFactory,
        Uri publicBlobUri,
        HttpContext context,
        CancellationToken token) =>
        Data.GetSeriesForUser(context, seriesId, clientFactory.TableStorageTvLibrarySeries, publicBlobUri, token)
            .Bind(data => data.Series.ForViewer(data.User, clientFactory.TableStorageTvSubscription, token));

    private static RenderFragment RetrackedToast(string title, SeriesRetracked retracked) =>
        retracked.CountCleared
            ? Notifications.CreateNotificationToast("Re-track",
                Notifications.TextBody(
                    $"{title} is tracked again. Its feed had reached the episode count, so the count was cleared: set the right one in Manage binding, or it won't complete by itself."),
                ToastType.Warning)
            : Notifications.CreateNotificationToast("Re-track",
                Notifications.TextBody($"{title} is tracked again. Missed releases are being indexed in the background."));
}
