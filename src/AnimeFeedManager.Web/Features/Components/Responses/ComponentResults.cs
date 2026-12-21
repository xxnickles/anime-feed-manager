using AnimeFeedManager.Web.BlazorComponents;
using Microsoft.AspNetCore.Components;

namespace AnimeFeedManager.Web.Features.Components.Responses;

internal static class ComponentResults
{
    extension<T, TError>(Task<Result<T, TError>> result) where TError : IDomainErrorSource
    {
        /// <summary>Renders the error as a notification titled <paramref name="errorTitle"/>.</summary>
        internal Task<RazorComponentResult> ToComponentResult(Func<T, RenderFragment[]> onSuccess,
            Func<TError, ErrorContent> toContent,
            string errorTitle)
        {
            return result.MatchToValue(
                ok => onSuccess(ok).AggregateComponents(StatusCodes.Status200OK),
                error =>
                {
                    var content = toContent(error);
                    var details = error.AsDomainError().ToString();
                    return new[] { Notifications.CreateErrorNotification(errorTitle, content, details) }
                        .AggregateComponents(content.StatusCode);
                });
        }

        internal Task<RazorComponentResult> ToComponentResult(Func<T, RenderFragment[]> onSuccess,
            Func<TError, ErrorContent> toContent,
            Func<ErrorContent, RenderFragment[]> onError)
        {
            return result.MatchToValue(
                ok => onSuccess(ok).AggregateComponents(StatusCodes.Status200OK),
                error =>
                {
                    var content = toContent(error);
                    return onError(content).AggregateComponents(content.StatusCode);
                });
        }

        internal PendingNotification<T, TError, TViewModel> ToComponentNotification<TViewModel>(TViewModel viewModel,
            Func<TError, ErrorContent> toContent)
            where TViewModel : class, new() => new(result, viewModel, toContent);
    }
}

/// <summary>A notification awaiting its component; <see cref="For{TComponent}"/> renders it.</summary>
internal sealed class PendingNotification<T, TError, TViewModel>(
    Task<Result<T, TError>> result,
    TViewModel viewModel,
    Func<TError, ErrorContent> toContent)
    where TError : IDomainErrorSource
    where TViewModel : class, new()
{
    internal Task<RazorComponentResult> For<TComponent>() where TComponent : INotifiableComponent<TViewModel>
    {
        return result.ToComponentResult(
            _ =>
            [
                TComponent.AsRenderFragment(viewModel),
                Notifications.CreateNotificationToast(
                    TComponent.SuccessNotificationTitle,
                    TComponent.OkNotificationContent(viewModel))
            ],
            toContent,
            TComponent.ErrorNotificationTitle);
    }
}
