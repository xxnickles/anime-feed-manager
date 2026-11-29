using AnimeFeedManager.Features.Tv.Subscriptions.Storage;
using AnimeFeedManager.Features.Tv.Subscriptions.Storage.Stores;

namespace AnimeFeedManager.Features.Tv.Library.Queries;

public static class LibraryQueries
{
    public static Task<Result<ImmutableArray<TvSeries>, StorageError>> GetTvLibrarySeries(
        this TvLibrary libraryGetter,
        SeriesSeason season,
        Uri publicBlobUri,
        CancellationToken cancellationToken) => libraryGetter(season, publicBlobUri, cancellationToken);

    public static Task<Result<ImmutableArray<UserTvSeries>, StorageError>> GetTvLibraryForUser(
        this Task<Result<ImmutableArray<TvSeries>, StorageError>> librarySeries,
        AppUser user,
        TvSubscriptions subscriptionsGetter,
        CancellationToken cancellationToken
    ) => librarySeries.Bind(libraryData =>
        EnhanceLibraryData(libraryData, user, subscriptionsGetter, cancellationToken));


    private static Task<Result<ImmutableArray<UserTvSeries>, StorageError>> EnhanceLibraryData(
        ImmutableArray<TvSeries> libraryData,
        AppUser user,
        TvSubscriptions subscriptionsGetter,
        CancellationToken cancellationToken
    )
    {
        if (user is AuthenticatedUser au)
        {
            return subscriptionsGetter(au.UserId, cancellationToken)
                .Map(subscriptions => libraryData
                    .Select(UserTvSeries (s) => s.ForUser(au, GetSubscriptionType(subscriptions, s.Id)))
                    .ToImmutableArray());
        }

        return Task.FromResult(
            Result<ImmutableArray<UserTvSeries>, StorageError>.Success([
                .. libraryData.Select(UserTvSeries (s) => s.ForAnonymous())
            ]));
    }


    extension(TvSeries series)
    {
        public PublicSeries ForAnonymous() => series.Status.ToString() switch
        {
            SeriesStatus.OngoingValue => new PublicSeries.Available(series),
            SeriesStatus.CompletedValue => new PublicSeries.Completed(series),
            _ => new PublicSeries.NotAvailable(series)
        };

        public SubscriberSeries ForUser(AuthenticatedUser user, SubscriptionType subscription) =>
            (series.Status.ToString(), subscription) switch
            {
                (SeriesStatus.CompletedValue, var type) => new SubscriberSeries.Completed(user, series, type == SubscriptionType.Subscribed),
                (_, SubscriptionType.Subscribed) => new SubscriberSeries.Subscribed(user, series),
                (_, SubscriptionType.Interested) => new SubscriberSeries.Interested(user, series),
                (SeriesStatus.OngoingValue, _) => new SubscriberSeries.AvailableForSubscription(user, series),
                _ => new SubscriberSeries.AvailableForFuture(user, series)
            };

        /// <summary>The series as <paramref name="user"/> sees it; signed-in users cost one subscription point read.</summary>
        public Task<Result<UserTvSeries, StorageError>> ForViewer(AppUser user,
            TvSubscriptionGetter subscriptionGetter,
            CancellationToken cancellationToken) =>
            user switch
            {
                AuthenticatedUser au => subscriptionGetter(au.UserId, series.Id, cancellationToken)
                    .Map(UserTvSeries (subscription) => series.ForUser(au, ToSubscriptionType(subscription?.Type))),
                _ => Task.FromResult(Result<UserTvSeries, StorageError>.Success(series.ForAnonymous()))
            };
    }

    // A completed series wins over any subscription state (it takes no user actions); the
    // subscription survives only as a flag. Otherwise subscription state wins over airing state.


    private static SubscriptionType GetSubscriptionType(ImmutableArray<SubscriptionStorage> subscriptions,
        string seriesId) =>
        ToSubscriptionType(subscriptions.FirstOrDefault(s => s.RowKey == seriesId)?.Type);

    private static SubscriptionType ToSubscriptionType(string? type) =>
        Enum.TryParse<SubscriptionType>(type, out var parsed) ? parsed : SubscriptionType.None;
}