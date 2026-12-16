using static AnimeFeedManager.Web.BlazorComponents.Email.Shared.EmailText;

namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <summary>Plain-text alternative for <see cref="RecoveryEmail" />.</summary>
public static class RecoveryEmailText
{
    public static string Render(RecoveryEmailModel model)
    {
        string[] body =
        [
            "PASSKEY RECOVERY",
            Divider,
            string.Empty,
            "Hi,",
            string.Empty,
            "We got a request to add a new passkey to your account.",
            "Open this link on the device you want to sign in with:",
            string.Empty,
            $"  {model.Link}",
            string.Empty,
            $"The link works once and expires in {model.ValidForMinutes} minutes.",
            string.Empty
        ];

        return string.Join(Environment.NewLine,
            body.Concat(Footer("If you didn't ask for this, ignore this email: nothing changes on your account.")));
    }
}
