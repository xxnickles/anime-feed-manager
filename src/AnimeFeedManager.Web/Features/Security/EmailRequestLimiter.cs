using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Web.Features.Security;

/// <summary>In-memory limits for emailed-link requests: per address, then across all addresses; resets on restart.</summary>
internal sealed class EmailRequestLimiter
{
    private const int PermitsPerEmail = 3;
    private const int PermitsPerHour = 20;

    // Separate budgets, so flooding one flow can't lock the other out.
    internal static readonly EmailRequestLimiter Recovery = new(PasskeyRecovery.LinkLifetime);
    internal static readonly EmailRequestLimiter Registration = new(RegistrationLink.LinkLifetime);

    private readonly PartitionedRateLimiter<Email> _limiter;

    // Per-address first, so a flooded address is refused before it spends the global budget.
    private EmailRequestLimiter(TimeSpan perEmailWindow) =>
        _limiter = PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<Email, string>(email => RateLimitPartition.GetFixedWindowLimiter(
                EmailKey(email),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitsPerEmail,
                    Window = perEmailWindow,
                    QueueLimit = 0
                })),
            PartitionedRateLimiter.Create<Email, string>(_ => RateLimitPartition.GetFixedWindowLimiter(
                "global",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitsPerHour,
                    Window = TimeSpan.FromHours(1),
                    QueueLimit = 0
                })));

    internal bool Permit(Email email)
    {
        using var lease = _limiter.AttemptAcquire(email);
        return lease.IsAcquired;
    }

    // Hashed so raw addresses are never held as partition keys.
    private static string EmailKey(Email email) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(((string)email).ToLowerInvariant())));
}
