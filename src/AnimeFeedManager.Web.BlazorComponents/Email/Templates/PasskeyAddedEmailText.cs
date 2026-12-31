using static AnimeFeedManager.Web.BlazorComponents.Email.Shared.EmailText;

namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <summary>Plain-text alternative for <see cref="PasskeyAddedEmail" />.</summary>
public static class PasskeyAddedEmailText
{
    public static string Render(PasskeyAddedEmailModel model)
    {
        string[] body =
        [
            "PASSKEY ADDED",
            Divider,
            string.Empty,
            "Hi,",
            string.Empty,
            "A new passkey was added to your Anime Feed Manager account. If you",
            "added it, there's nothing to do. If you didn't, remove it from your",
            "account page:",
            string.Empty,
            $"  {model.AccountLink}",
            string.Empty
        ];

        return string.Join(Environment.NewLine,
            body.Concat(Footer("You got this email because a passkey was added to your account.")));
    }
}
