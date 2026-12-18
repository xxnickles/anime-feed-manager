namespace AnimeFeedManager.Features.User.Authentication.Events;

/// <summary>Raw address: the consumer parses it again, since anything can land on the queue.</summary>
public sealed record RegistrationLinkRequested(string Email) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "registration-link-request";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, UserJsonContext.Default.RegistrationLinkRequested);
    }
}
