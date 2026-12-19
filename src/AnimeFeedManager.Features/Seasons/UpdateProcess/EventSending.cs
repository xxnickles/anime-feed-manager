using AnimeFeedManager.Features.Seasons.Events;
using AnimeFeedManager.Features.Tv.Artwork.Events;

namespace AnimeFeedManager.Features.Seasons.UpdateProcess;

public static class EventSending
{
    public static Task<Result<SeasonUpdateResult, SeasonUpdateError>> SentEvents(
        this Task<Result<SeasonUpdateData, SeasonUpdateError>> result,
        DomainCollectionSender domainPostman,
        SeriesSeason seriesSeason,
        CancellationToken cancellationToken) =>
        result
            .Map(d => (d.Plan, Result: d.Plan switch
            {
                NoUpdateRequired => new SeasonUpdateResult(seriesSeason, SeasonUpdateStatus.NoChanges),
                NewSeason => new SeasonUpdateResult(seriesSeason, SeasonUpdateStatus.New),
                ExistentSeason or ReplaceLatestSeason => new SeasonUpdateResult(seriesSeason, SeasonUpdateStatus.Updated)
            }))
            .Bind(d => domainPostman([..GetOnCompletedEvents(d.Result), ..GetFollowUpMessages(d.Plan, seriesSeason)],
                    cancellationToken)
                .Map(_ => d.Result))
            .SendOnError(domainPostman, [GetOnErrorEvent(seriesSeason)], cancellationToken);


    // Only a real creation reaches the browser; every outcome is kept in the admin event history.
    private static SystemEvent[] GetOnCompletedEvents(SeasonUpdateResult data) =>
        data.SeasonUpdateStatus is SeasonUpdateStatus.New
            ? [CreateStoredEvent(data, EventType.Completed), CreateNewSeasonEvent(data.Season)]
            : [CreateStoredEvent(data, EventType.Completed)];

    // A newly featured season refreshes the auth-page artwork.
    private static DomainMessage[] GetFollowUpMessages(SeasonPlan plan, SeriesSeason season) =>
        plan is ReplaceLatestSeason ? [new FeaturedArtworkRequested(season)] : [];

    private static SystemEvent GetOnErrorEvent(SeriesSeason data) =>
        CreateStoredEvent(new SeasonUpdateResult(data, SeasonUpdateStatus.Error), EventType.Error);

    private static SystemEvent CreateStoredEvent(SeasonUpdateResult data, EventType type) => new(
        TargetConsumer.Admin(), EventTarget.LocalStorage, type, data.AsEventPayload());

    private static SystemEvent CreateNewSeasonEvent(SeriesSeason season) => new(
        TargetConsumer.Everybody(), EventTarget.Browser, EventType.Information,
        new NewSeasonAdded(season).AsEventPayload());
}
