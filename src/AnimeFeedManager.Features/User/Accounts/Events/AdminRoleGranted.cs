namespace AnimeFeedManager.Features.User.Accounts.Events;

/// <summary>Raw address: the consumer parses it again, since anything can land on the queue.</summary>
public sealed record AdminRoleGranted(string Email) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "admin-role-granted";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.AdminRoleGranted);
    }
}
