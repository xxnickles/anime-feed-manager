namespace AnimeFeedManager.Features.User.Recovery.Storage;

/// <summary>Pending recovery link; <see cref="RowKey"/> is the <see cref="RecoveryTokenHash"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.Users)]
public sealed class RecoveryLinkStorage : ITableEntity
{
    internal const string Partition = "recovery-link";

    public string? PartitionKey { get; set; } = Partition;
    public string? RowKey { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
