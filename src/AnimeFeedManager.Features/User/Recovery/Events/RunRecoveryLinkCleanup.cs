namespace AnimeFeedManager.Features.User.Recovery.Events;

/// <summary>Manual run of the expired recovery link cleanup; queues reject empty payloads, so <paramref name="Run"/> is filler.</summary>
public sealed record RunRecoveryLinkCleanup(bool Run = true) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "run-recovery-link-cleanup";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.RunRecoveryLinkCleanup);
    }
}
