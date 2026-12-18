using static AnimeFeedManager.Web.BlazorComponents.Email.Shared.EmailText;

namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <summary>Plain-text alternative for <see cref="RegistrationEmail" />.</summary>
public static class RegistrationEmailText
{
    public static string Render(RegistrationEmailModel model)
    {
        string[] body =
        [
            "CREATE YOUR ACCOUNT",
            Divider,
            string.Empty,
            "Hi,",
            string.Empty,
            "Someone asked to create an Anime Feed Manager account with this address.",
            "Open this link on the device you want to sign in with to create your passkey:",
            string.Empty,
            $"  {model.Link}",
            string.Empty,
            $"The link works once and expires in {model.ValidForMinutes} minutes.",
            string.Empty
        ];

        return string.Join(Environment.NewLine,
            body.Concat(Footer("If you didn't ask for this, ignore this email: no account is created without this link.")));
    }
}
