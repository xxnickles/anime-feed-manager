using static AnimeFeedManager.Web.BlazorComponents.Email.Shared.EmailText;

namespace AnimeFeedManager.Web.BlazorComponents.Email.Templates;

/// <summary>Plain-text alternative for <see cref="AdminGrantedEmail" />.</summary>
public static class AdminGrantedEmailText
{
    public static string Render(AdminGrantedEmailModel model)
    {
        string[] body =
        [
            "ADMIN ACCESS",
            Divider,
            string.Empty,
            "Hi,",
            string.Empty,
            "Your Anime Feed Manager account is now an admin. You'll be asked to",
            "sign in again; after that, the admin tools show up in the menu:",
            string.Empty,
            $"  {model.AdminLink}",
            string.Empty
        ];

        return string.Join(Environment.NewLine,
            body.Concat(Footer("You got this email because an admin gave your account admin access.")));
    }
}
