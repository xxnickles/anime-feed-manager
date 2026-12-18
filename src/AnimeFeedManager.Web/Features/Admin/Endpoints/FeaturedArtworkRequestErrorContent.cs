using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Web.BlazorComponents.Toast;

namespace AnimeFeedManager.Web.Features.Admin.Endpoints;

internal static class FeaturedArtworkRequestErrorContent
{
    extension(FeaturedArtworkRequestError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            StorageError storage => storage.ToContent(),
            NoLatestSeason => new ErrorContent(StatusCodes.Status409Conflict, ToastType.Warning,
                Notifications.TextBody("There is no featured season to take artwork from.")),
            DeliveryError delivery => delivery.ToContent()
        };
    }
}
