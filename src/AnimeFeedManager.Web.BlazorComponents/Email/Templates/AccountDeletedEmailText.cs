using static AnimeFeedManager.Web.BlazorComponents.Email.Shared.EmailText;

namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <summary>Plain-text alternative for <see cref="AccountDeletedEmail" />.</summary>
public static class AccountDeletedEmailText
{
    public static string Render(AccountDeletedEmailModel model)
    {
        string[] body =
        [
            "ACCOUNT DELETED",
            Divider,
            string.Empty,
            "Hi,",
            string.Empty,
            "Your Anime Feed Manager account has been deleted, along with its",
            "subscriptions, interested series and notifications.",
            string.Empty,
            "Remove your saved passkeys: the passkeys you created for this site no",
            "longer work. Delete them from your password manager or your device's",
            "passkey settings so they don't linger.",
            string.Empty,
            "You can register again any time with the same email:",
            string.Empty,
            $"  {model.HomeLink}",
            string.Empty
        ];

        return string.Join(Environment.NewLine,
            body.Concat(Footer("You got this email because your Anime Feed Manager account was deleted.")));
    }
}
