using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Web.Features.Security;

/// <summary>In-memory limits for recovery requests: per address, then across all addresses; resets on restart.</summary>
internal static class RecoveryRequestLimiter
{
    private const int PermitsPerEmail = 3;
    private const int PermitsPerHour = 20;

    // Per-address first, so a flooded address is refused before it spends the global budget.
    private static readonly PartitionedRateLimiter<Email> Limiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<Email, string>(email => RateLimitPartition.GetFixedWindowLimiter(
            EmailKey(email),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = PermitsPerEmail,
                Window = PasskeyRecovery.LinkLifetime,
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

    internal static bool Permit(Email email)
    {
        using var lease = Limiter.AttemptAcquire(email);
        return lease.IsAcquired;
    }

    // Hashed so raw addresses are never held as partition keys.
    private static string EmailKey(Email email) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(((string)email).ToLowerInvariant())));
}
