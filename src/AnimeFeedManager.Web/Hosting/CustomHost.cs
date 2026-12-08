using System.Security.Cryptography;
using System.Text;
using AspireDefaults = AnimeFeedManager.ServiceDefaults.Extensions;

namespace AnimeFeedManager.Web.Hosting;

internal static class CustomHost
{
    private const string HostNameKey = "WebApp:CustomHostName";
    private const string ProbeTokenHeader = "x-ms-auth-internal-token";
    private const string ProbeTokenSourceKey = "WEBSITE_AUTH_ENCRYPTION_KEY";

    /// <summary>Answers 403 to every host but the configured custom hostname; no-op when none is configured.</summary>
    /// <remarks>App Service health probes target the default hostname, so authenticated probes to the health path pass.</remarks>
    public static WebApplication UseCustomHostOnly(this WebApplication app)
    {
        var hostName = app.Configuration[HostNameKey];
        if (string.IsNullOrWhiteSpace(hostName)) return app;

        var probeToken = ProbeToken(app.Configuration[ProbeTokenSourceKey]);
        if (probeToken is null)
            app.Logger.LogWarning(
                "WEBSITE_AUTH_ENCRYPTION_KEY is not set; health probes to non-custom hosts are let through unauthenticated");

        app.Use((context, next) =>
            IsCustomHost(context.Request, hostName) || IsHealthProbe(context.Request, probeToken)
                ? next(context)
                : Forbid(context.Response));

        return app;
    }

    private static bool IsCustomHost(HttpRequest request, string hostName) =>
        string.Equals(request.Host.Host, hostName, StringComparison.OrdinalIgnoreCase);

    private static bool IsHealthProbe(HttpRequest request, byte[]? probeToken) =>
        request.Path.Equals(AspireDefaults.HealthEndpointPath, StringComparison.OrdinalIgnoreCase)
        && (probeToken is null || CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(request.Headers[ProbeTokenHeader].ToString()), probeToken));

    // Probe token = base64(SHA-256(WEBSITE_AUTH_ENCRYPTION_KEY)), per App Service health check docs.
    private static byte[]? ProbeToken(string? source) =>
        string.IsNullOrEmpty(source)
            ? null
            : Encoding.UTF8.GetBytes(Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(source))));

    private static Task Forbid(HttpResponse response)
    {
        response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
