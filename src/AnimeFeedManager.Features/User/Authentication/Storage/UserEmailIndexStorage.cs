namespace AnimeFeedManager.Features.User.Authentication.Storage;

/// <summary>Email → user id lookup; keys from <see cref="UserKeys.EmailPartition"/> and <see cref="UserKeys.EmailIndexRow"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.Users)]
public sealed class UserEmailIndexStorage : ITableEntity
{
    public string? PartitionKey { get; set; }
    public string? RowKey { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
    public string UserId { get; set; } = string.Empty;
}
