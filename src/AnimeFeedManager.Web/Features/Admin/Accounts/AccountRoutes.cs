namespace AnimeFeedManager.Web.Features.Admin.Accounts;

internal static class AccountRoutes
{
    public const string Role = "/admin/accounts/role";
    public const string Remove = "/admin/accounts/remove";

    public static string Page(string userId) => $"/admin/accounts/{Uri.EscapeDataString(userId)}";
}
