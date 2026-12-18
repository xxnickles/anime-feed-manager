using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Web.Features.Tv.Endpoints;

namespace AnimeFeedManager.Web.Features.Security;

[Widens<AccountDeletionError, RoleChangeError, AccountSearchError>]
internal partial union AccountActionError(UserIsAnonymous, ValidationError, AccountError, StorageError, DeliveryError);

internal static class AccountActionErrors
{
    extension(AccountActionError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            UserIsAnonymous anonymous => anonymous.ToContent(),
            ValidationError validation => validation.ToContent(),
            AccountError account => account.ToContent(),
            StorageError storage => storage.ToContent(),
            DeliveryError delivery => delivery.ToContent()
        };

        internal RazorComponentResult ToErrorResult(string title)
        {
            var content = error.ToContent();
            return new[] { Notifications.CreateErrorNotification(title, content, error.Value?.ToString()) }
                .AggregateComponents(content.StatusCode);
        }
    }
}
