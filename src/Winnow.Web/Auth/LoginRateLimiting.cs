using System.Threading.RateLimiting;

namespace Winnow.Web.Auth;

/// <summary>At most 5 sign-in attempts per client per 15 minutes (001 FR-031). The sign-in page asks, so that it can say how long to wait.</summary>
public sealed class LoginAttempts : IDisposable
{
    public const int Limit = 5;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(client =>
        RateLimitPartition.GetFixedWindowLimiter(
            client, _ => new FixedWindowRateLimiterOptions { PermitLimit = Limit, Window = Window, QueueLimit = 0 }));

    /// <summary>Counts one attempt. Null when it is allowed, otherwise how long this client has to wait.</summary>
    public TimeSpan? Count(string client)
    {
        using var lease = _limiter.AttemptAcquire(client);
        return lease.IsAcquired ? null : lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : Window;
    }

    public void Dispose() => _limiter.Dispose();
}
