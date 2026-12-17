namespace AnimeFeedManager.Features.User.Recovery.Events;

/// <summary>Raw address: the consumer parses it again, since anything can land on the queue.</summary>
public sealed record PasskeyRecoveryRequested(string Email) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "passkey-recovery-request";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.PasskeyRecoveryRequested);
    }
}
