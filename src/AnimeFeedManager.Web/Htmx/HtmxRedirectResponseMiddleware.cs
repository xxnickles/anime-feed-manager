using AnimeFeedManager.Web.Htmx.Static;

namespace AnimeFeedManager.Web.Htmx;

/// <summary>
/// Turns a 302/303 on an htmx request into a 200 carrying HX-Redirect, so htmx does a full page load of the target.
/// Not HX-Location: htmx follows it from &lt;body&gt; without HX-Boosted, so the target renders as a shell-less Partial.
/// </summary>
public sealed class HtmxRedirectResponseMiddleware
{
    private readonly RequestDelegate _next;

    public HtmxRedirectResponseMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var requestType = context.Features.Get<HtmxRequestFeature>()?.RequestType ?? new Html();
            if (context.Response.StatusCode is not (302 or 303) ||
                requestType is not (HxBoosted or Partial)) return Task.CompletedTask;

            var location = context.Response.Headers["Location"].ToString();
            context.Response.HxRedirect(location);
            context.Response.StatusCode = 200;
            return Task.CompletedTask;
        });
        await _next(context);
    }
}