namespace AnimeFeedManager.Features.User.Passkeys.Storage;

/// <summary>PartitionKey is the owner's user id; RowKey is <see cref="PasskeyKeys.Row"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.Users)]
public sealed class PasskeyStorage : ITableEntity
{
    public string? PartitionKey { get; set; }
    public string? RowKey { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
    public byte[] CredentialId { get; set; } = [];
    public byte[] PublicKey { get; set; } = [];

    // Tables has no unsigned type.
    public long SignCount { get; set; }

    /// <summary>Comma-joined.</summary>
    public string Transports { get; set; } = string.Empty;

    public bool IsUserVerified { get; set; }
    public bool IsBackupEligible { get; set; }
    public bool IsBackedUp { get; set; }
    public byte[] Aaguid { get; set; } = [];
    public byte[] AttestationObject { get; set; } = [];
    public byte[] ClientDataJson { get; set; } = [];
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastUsedAt { get; set; }
}

/// <summary>Credential id → owner lookup; keys from <see cref="PasskeyKeys.IndexPartition"/> and <see cref="PasskeyKeys.IndexRow"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.Users)]
public sealed class PasskeyIndexStorage : ITableEntity
{
    public string? PartitionKey { get; set; }
    public string? RowKey { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
    public string UserId { get; set; } = string.Empty;
}
