namespace AnimeFeedManager.Features.User.Passkeys.Events;

/// <summary>Raw values: the consumer parses them again, since anything can land on the queue.</summary>
public sealed record PasskeyAdded(string UserId, string Email) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "passkey-added";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.PasskeyAdded);
    }
}
