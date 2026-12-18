namespace AnimeFeedManager.Features.User.EmailLinks.Events;

/// <summary>Manual run of the expired email link cleanup; queues reject empty payloads, so <paramref name="Run"/> is filler.</summary>
public sealed record RunEmailLinkCleanup(bool Run = true) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "run-email-link-cleanup";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.RunEmailLinkCleanup);
    }
}
