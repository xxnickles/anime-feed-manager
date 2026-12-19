using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.Seasons.Events;
using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Web.Features.Admin.SeasonCards;

namespace AnimeFeedManager.Web.Features.Admin.Endpoints;

internal static class SeasonAdminHandlers
{
    private static readonly ActivitySource Source = new(Telemetry.WebAdminSource);

    internal static async Task<RazorComponentResult> SetFeatured(
        [FromForm] FeaturedSeasonViewModel viewModel,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<FeaturedSeasonUpdate> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.SetFeaturedSeasonSpan);
        return await Validate(viewModel)
            .MapError(error => (AdminCommandError)error)
            .Bind(vm => vm.Season.ParseAsSeriesSeason())
            .Map(season => season with {IsLatest = true})
            .Bind(season => domainPostman.SendMessages([new SeasonUpdated(season)], cancellationToken))
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentNotification(viewModel, error => error.ToContent())
            .For<FeaturedSeasonUpdate>();
    }

    internal static async Task<RazorComponentResult> RegenerateFeaturedArtwork(
        [FromForm] Noop noop,
        [FromServices] ITableClientFactory tableClientFactory,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<FeaturedArtworkTrigger> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.RegenerateFeaturedArtworkSpan);
        return await FeaturedArtworkRequest.ForFeaturedSeason(tableClientFactory.TableStorageLatestSeason,
                domainPostman.SendMessages, cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentNotification(new Noop(), error => error.ToContent())
            .For<FeaturedArtworkTrigger>();
    }

    internal static async Task<RazorComponentResult> RegenerateSeasonCardArtwork(
        [FromForm] Noop noop,
        [FromServices] IDomainPostman domainPostman,
        [FromServices] ILogger<SeasonCardArtworkTrigger> logger,
        CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AdminTelemetry.RegenerateSeasonCardArtworkSpan);
        return await domainPostman.SendMessages([new SeasonCardArtworkRequested()], cancellationToken)
            .MarkActivityErroredOnError()
            .FlushLogs(logger)
            .ToComponentNotification(new Noop(), error => error.ToContent())
            .For<SeasonCardArtworkTrigger>();
    }
}
