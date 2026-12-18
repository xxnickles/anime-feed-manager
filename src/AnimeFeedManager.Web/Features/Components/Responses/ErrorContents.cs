using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.Scrapping;
using AnimeFeedManager.Features.Tv.Subscriptions.Management;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Web.BlazorComponents.Toast;
using AnimeFeedManager.Web.Features.Tv.Endpoints;
using static AnimeFeedManager.Web.Features.Components.Responses.Notifications;

namespace AnimeFeedManager.Web.Features.Components.Responses;

// Client-facing text: fixed strings, our validation messages, or messages a leaf authors.
// Never the Message of a leaf that wraps an exception.
internal static class ErrorContents
{
    extension(ValidationError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            ValidationError.Fields fields => Invalid(fields.Errors.SelectMany(field => field.Errors)),
            ValidationError.Form form => Invalid(form.ValidationResults
                .Select(result => result.ErrorMessage)
                .OfType<string>())
        };
    }

    extension(StorageError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            StorageError.NotFound => new ErrorContent(StatusCodes.Status404NotFound, ToastType.Info,
                TextBody("The requested resource was not found.")),
            StorageError.Conflict => new ErrorContent(StatusCodes.Status409Conflict, ToastType.Warning,
                TextBody("This item changed since it was loaded. Reload and try again.")),
            StorageError.RequestFailed or StorageError.TableNotConfigured or StorageError.AlreadyExists
                or StorageError.UnreadablePayload or StorageError.InvalidRecord or StorageError.BatchFailed =>
                ErrorContent.Fault("An internal server error occurred. Please try again later.")
        };
    }

    extension(DeliveryError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            DeliveryError.NotDelivered or DeliveryError.BatchFailed =>
                ErrorContent.Fault("The request couldn't be queued. Please try again later."),
            DeliveryError.NoTargetBox => ErrorContent.Unexpected
        };
    }

    extension(AuthError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            AuthError.RequestFailed => ErrorContent.Unexpected,
            AuthError.UserNotFound => new ErrorContent(StatusCodes.Status404NotFound, ToastType.Warning,
                TextBody("No account matches these details.")),
            AuthError.PasskeyRejected => new ErrorContent(StatusCodes.Status400BadRequest, ToastType.Warning,
                TextBody("We couldn't verify your passkey. Please try again.")),
            AuthError.PasskeyCeremonyExpired => new ErrorContent(StatusCodes.Status400BadRequest, ToastType.Warning,
                TextBody("The passkey request expired. Please try again.")),
            AuthError.PasskeyAlreadyRegistered => new ErrorContent(StatusCodes.Status409Conflict, ToastType.Warning,
                TextBody("This passkey is already registered.")),
            AuthError.UserAlreadyExists => new ErrorContent(StatusCodes.Status409Conflict, ToastType.Warning,
                TextBody("An account with this email already exists.")),
            AuthError.EmailLinkInvalid => new ErrorContent(StatusCodes.Status404NotFound, ToastType.Warning,
                TextBody("This link is invalid or has already been used.")),
            AuthError.EmailLinkExpired => new ErrorContent(StatusCodes.Status410Gone, ToastType.Warning,
                TextBody("This link has expired.")),
            AuthError.EmailLinkRateLimited => new ErrorContent(StatusCodes.Status429TooManyRequests, ToastType.Warning,
                TextBody("Too many requests. Try again in a few minutes."))
        };
    }

    extension(AccountError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            AccountError.AccountNotFound => new ErrorContent(StatusCodes.Status404NotFound, ToastType.Warning,
                TextBody("No account matches these details.")),
            AccountError.AdminNotRemovable => new ErrorContent(StatusCodes.Status403Forbidden, ToastType.Warning,
                TextBody("Admin accounts can't be removed. Revoke the admin role first.")),
            AccountError.OwnRoleUnchangeable => new ErrorContent(StatusCodes.Status403Forbidden, ToastType.Warning,
                TextBody("You can't change your own role."))
        };
    }

    extension(ScrapeError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            ScrapeError.RateLimited => new ErrorContent(StatusCodes.Status503ServiceUnavailable, ToastType.Error,
                TextBody("AnimeSchedule is refusing requests. Try again in a few hours.")),
            ScrapeError.Challenged => Upstream("Nyaa answered with a challenge page. Try again later."),
            ScrapeError.SourceUnavailable => Upstream("SubsPlease didn't return a schedule. Try again later."),
            ScrapeError.RequestFailed => Upstream("The request to the source failed. Try again later."),
            ScrapeError.UnusablePayload or ScrapeError.UnusableItems => Upstream("The source returned nothing usable.")
        };
    }

    extension(NoFeed error)
    {
        internal ErrorContent ToContent() =>
            new(StatusCodes.Status422UnprocessableEntity, ToastType.Warning, TextBody(error.Message));
    }

    extension(AlreadySubscribed error)
    {
        internal ErrorContent ToContent() =>
            new(StatusCodes.Status409Conflict, ToastType.Warning, TextBody(error.Message));
    }

    extension(UserIsAnonymous error)
    {
        internal ErrorContent ToContent() =>
            new(StatusCodes.Status403Forbidden, ToastType.Warning, TextBody("You need to be signed in to do that."));
    }

    extension(StorageRequestError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            ValidationError validation => validation.ToContent(),
            StorageError storage => storage.ToContent()
        };
    }

    extension(RegistrationError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            ValidationError validation => validation.ToContent(),
            StorageError storage => storage.ToContent(),
            AuthError auth => auth.ToContent(),
            DeliveryError delivery => delivery.ToContent()
        };
    }

    extension(RequestRegistrationLinkError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            ValidationError validation => validation.ToContent(),
            AuthError auth => auth.ToContent(),
            DeliveryError delivery => delivery.ToContent()
        };
    }

    extension(RequestRecoveryLinkError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            ValidationError validation => validation.ToContent(),
            AuthError auth => auth.ToContent(),
            DeliveryError delivery => delivery.ToContent()
        };
    }

    extension(RecoveryLinkError error)
    {
        internal ErrorContent ToContent() => error switch
        {
            StorageError storage => storage.ToContent(),
            AuthError auth => auth.ToContent()
        };
    }

    private static ErrorContent Invalid(IEnumerable<string> messages) =>
        new(StatusCodes.Status422UnprocessableEntity, ToastType.Warning, TextBody(string.Join(", ", messages)));

    private static ErrorContent Upstream(string message) =>
        new(StatusCodes.Status502BadGateway, ToastType.Error, TextBody(message));
}
