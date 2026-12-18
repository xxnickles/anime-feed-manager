namespace AnimeFeedManager.Features.SystemEvents.Storage.Stores;

public delegate Task<Result<Unit, StorageError>> EventUpdater(EventStorage systemEvent,
    CancellationToken cancellationToken = default);

/// <summary>Deletes every event addressed to the user alone; returns how many.</summary>
public delegate Task<Result<int, StorageError>> UserEventsPurger(NoEmptyString userId,
    CancellationToken cancellationToken = default);

public static class EventStore
{
    public static EventUpdater TableStorageEventUpdater(this ITableClientFactory clientFactory) =>
        (systemEvent, cancellationToken) => clientFactory.GetClient<EventStorage>()
            .Bind(client => client.UpsertEvent(systemEvent, cancellationToken));

    public static UserEventsPurger TableStorageUserEventsPurger(this ITableClientFactory clientFactory) =>
        (userId, cancellationToken) => clientFactory.GetClient<EventStorage>()
            .WithOperationName(nameof(TableStorageUserEventsPurger))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Bind(client => client.DeletePartition<EventStorage>(TargetConsumer.User(userId), cancellationToken));
    
    
    private static Task<Result<Unit, StorageError>> UpsertEvent(
        this TableClient tableClient,
        EventStorage systemEvent,
        CancellationToken cancellationToken = default)
    {
        return tableClient
            .TryExecute<EventStorage>(client => client.UpsertEntityAsync(systemEvent, cancellationToken: cancellationToken))
            .WithDefaultMap();
    }
}