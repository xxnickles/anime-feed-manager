using AnimeFeedManager.Features.Tv.Library.Queries;
using AnimeFeedManager.Web.Features.Components.Badge;

namespace AnimeFeedManager.Web.Features.Tv;

internal static class SeriesStatusBadge
{
    public static (string Text, StatusType Type) For(UserTvSeries series) => series switch
    {
        PublicSeries.Available or SubscriberSeries.AvailableForSubscription => ("Available", StatusType.Success),
        SubscriberSeries.Subscribed => ("Subscribed", StatusType.Primary),
        SubscriberSeries.Interested => ("Interested", StatusType.Secondary),
        PublicSeries.Completed or SubscriberSeries.Completed => ("Completed", StatusType.Info),
        PublicSeries.NotAvailable or SubscriberSeries.AvailableForFuture => ("Not Available", StatusType.Warning)
    };
}
