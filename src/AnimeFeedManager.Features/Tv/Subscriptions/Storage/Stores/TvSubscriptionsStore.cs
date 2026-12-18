namespace AnimeFeedManager.Features.Tv.Subscriptions.Storage.Stores;

public delegate Task<Result<Unit, StorageError>> TvSubscriptionUpdater(SubscriptionStorage subscription, CancellationToken token);

public delegate Task<Result<Unit, StorageError>> TvSubscriptionsRemover(string user, string seriesId, CancellationToken token);

public delegate Task<Result<Unit, StorageError>> TvSubscriptionsUpdater(IEnumerable<SubscriptionStorage> subscriptions,
    CancellationToken token);

/// <summary>Deletes every subscription and interested series of the user; returns how many.</summary>
public delegate Task<Result<int, StorageError>> UserSubscriptionsPurger(NoEmptyString userId, CancellationToken token);

public static class TvSubscriptionsStore
{
    extension(ITableClientFactory clientFactory)
    {
        public TvSubscriptionUpdater TableStorageTvSubscriptionUpdater =>
            (subscription, token) => clientFactory.GetClient<SubscriptionStorage>()
                .Bind(client => client.UpsertSubscription(subscription, token));

        public TvSubscriptionsRemover TableStorageTvSubscriptionsRemover =>
            (user, seriesId, token) => clientFactory.GetClient<SubscriptionStorage>()
                .Bind(client => client.RemoveSubscription(user, seriesId, token));

        public TvSubscriptionsUpdater TableStorageTvSubscriptionsUpdater =>
            (subscriptions, token) => clientFactory.GetClient<SubscriptionStorage>()
                .Bind(client => client.AddBatch(subscriptions, token));

        public UserSubscriptionsPurger TableStorageUserSubscriptionsPurger =>
            (userId, token) => clientFactory.GetClient<SubscriptionStorage>()
                .WithOperationName(nameof(UserSubscriptionsPurger))
                .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
                .Bind(client => client.DeletePartition<SubscriptionStorage>(userId, token));
    }


    extension(TableClient tableClient)
    {
        private Task<Result<Unit, StorageError>> UpsertSubscription(SubscriptionStorage subscription, CancellationToken token) =>
            tableClient.TryExecute<SubscriptionStorage>(client =>
                    client.UpsertEntityAsync(subscription, cancellationToken: token))
                .WithOperationName(nameof(TvSubscriptionsStore))
                .WithLogProperties([
                    new KeyValuePair<string, object>(Telemetry.UserIdTag, subscription.PartitionKey ?? string.Empty),
                    new KeyValuePair<string, object>(Telemetry.SeriesIdTag, subscription.RowKey ?? string.Empty)
                ])
                .WithDefaultMap();

        private Task<Result<Unit, StorageError>> RemoveSubscription(string user,
            string seriesId,
            CancellationToken token) =>
            tableClient.TryExecute<SubscriptionStorage>(client =>
                    client.DeleteEntityAsync(user, seriesId, cancellationToken: token))
                .WithOperationName(nameof(RemoveSubscription))
                .WithLogProperties([
                    new KeyValuePair<string, object>(Telemetry.UserIdTag, user),
                    new KeyValuePair<string, object>(Telemetry.SeriesIdTag, seriesId)
                ])
                .WithDefaultMap();
    }
}