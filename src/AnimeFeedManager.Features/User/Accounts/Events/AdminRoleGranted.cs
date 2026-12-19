namespace AnimeFeedManager.Features.User.Accounts.Events;

/// <summary>Raw values: the consumer parses them again, since anything can land on the queue.</summary>
public sealed record AdminRoleGranted(string UserId, string Email) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "admin-role-granted";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.AdminRoleGranted);
    }
}
