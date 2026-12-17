namespace AnimeFeedManager.Web.Features.Security;

internal static class SecurityTelemetry
{
    public const string RegisterSpan = "Security.Register";
    public const string LoginSpan = "Security.Login";
    public const string AddCredentialSpan = "Security.AddCredential";
    public const string RecoveryRequestSpan = "Security.RecoveryRequest";
    public const string RecoveryInspectSpan = "Security.RecoveryInspect";
    public const string RecoveryConfirmSpan = "Security.RecoveryConfirm";
}
