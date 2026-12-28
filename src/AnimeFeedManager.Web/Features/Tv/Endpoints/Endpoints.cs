using AnimeFeedManager.Web.Features.Tv.Controls;
using AnimeFeedManager.Web.Features.Tv.SeriesReleases;

namespace AnimeFeedManager.Web.Features.Tv.Endpoints;

public static class Endpoints
{
    public static void MapTvSubscriptionsEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost(ForInterested.Route, InterestedHandlers.AddSeriesToInterested)
            .RequireAuthorization();
        
        group.MapPost(ForInterestedRemoval.Route, InterestedHandlers.RemoveInterestedSeries)
            .RequireAuthorization();
        
        group.MapPost(ForSubscription.Route, SubscriptionHandlers.Subscribe)
            .RequireAuthorization();
        
        group.MapPost(ForSubscriptionRemoval.Route,SubscriptionHandlers.Unsubscribe)
            .RequireAuthorization();
        
        group.MapPost(ReleasesStatus.SubscriptionRoute, ReleasesStatusHandlers.ToggleSubscription)
            .RequireAuthorization();

        group.MapPost(ReleasesStatus.InterestedRoute, ReleasesStatusHandlers.ToggleInterested)
            .RequireAuthorization();

        group.MapPost(SeriesDeleter.Route,LibraryManagement.RemoveSeries)
            .RequireAuthorization(Policies.AdminRequired);

        group.MapPost(SeriesCompleter.Route, TrackingHandlers.Complete)
            .RequireAuthorization(Policies.AdminRequired);

        group.MapPost(SeriesRetracker.Route, TrackingHandlers.Retrack)
            .RequireAuthorization(Policies.AdminRequired);
    }
}