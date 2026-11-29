using AnimeFeedManager.Web.Features.Tv.Controls;
using AnimeFeedManager.Web.Features.Tv.SeriesReleases;
using Azure.Storage.Blobs;

namespace AnimeFeedManager.Web.Features.Tv.Endpoints;

internal static class ReleasesStatusHandlers
{
    internal static Task<RazorComponentResult> ToggleSubscription(
        [FromForm] TvSeriesActionViewModel viewModel,
        [FromServices] ITableClientFactory clientFactory,
        [FromServices] BlobServiceClient blobServiceClient,
        [FromServices] ILogger<ReleasesStatus> logger,
        HttpContext context,
        CancellationToken cancellationToken) =>
        SubscriptionHandlers.ToggleSubscription(viewModel, ReleasesStatus.AsRenderFragment, clientFactory,
            blobServiceClient.Uri, logger, context, cancellationToken);

    internal static Task<RazorComponentResult> ToggleInterested(
        [FromForm] TvSeriesActionViewModel viewModel,
        [FromServices] ITableClientFactory clientFactory,
        [FromServices] BlobServiceClient blobServiceClient,
        [FromServices] ILogger<ReleasesStatus> logger,
        HttpContext context,
        CancellationToken cancellationToken) =>
        InterestedHandlers.ToggleInterested(viewModel, ReleasesStatus.AsRenderFragment, clientFactory,
            blobServiceClient.Uri, logger, context, cancellationToken);
}
