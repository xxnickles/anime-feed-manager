namespace AnimeFeedManager.Features.User.EmailLinks.Storage;

/// <summary>Pending emailed link; <see cref="RowKey"/> is the <see cref="EmailLinkTokenHash"/>.</summary>
[WithTableName(AzureTableMap.StoreTo.Users)]
public sealed class EmailLinkStorage : ITableEntity
{
    internal const string Partition = "email-link";

    public string? PartitionKey { get; set; } = Partition;
    public string? RowKey { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }

    /// <summary>One of <see cref="EmailLinkPurpose"/>; a link only works for the flow that issued it.</summary>
    public string Purpose { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    /// <summary>Set for registration links only.</summary>
    public string Email { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}

// Strings, not an enum: table LINQ filters compare enums as numbers and silently match nothing.
public static class EmailLinkPurpose
{
    public const string Recovery = "recovery";
    public const string Registration = "registration";
}
