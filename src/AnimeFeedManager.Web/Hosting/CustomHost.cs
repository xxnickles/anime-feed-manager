namespace AnimeFeedManager.Web.Hosting;

internal static class CustomHost
{
    internal const string HostNameKey = "WebApp:CustomHostName";

    /// <summary>Answers 403 to every host but the configured custom hostname; no-op when none is configured.</summary>
    /// <remarks>Short-circuited endpoints (<c>/health</c>, <c>/alive</c>) run in routing, ahead of this, so they answer on any host.</remarks>
    public static WebApplication UseCustomHostOnly(this WebApplication app)
    {
        var hostName = app.Configuration[HostNameKey];
        if (string.IsNullOrWhiteSpace(hostName)) return app;

        app.Use((context, next) =>
            string.Equals(context.Request.Host.Host, hostName, StringComparison.OrdinalIgnoreCase)
                ? next(context)
                : Forbid(context.Response));

        return app;
    }

    private static Task Forbid(HttpResponse response)
    {
        response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
