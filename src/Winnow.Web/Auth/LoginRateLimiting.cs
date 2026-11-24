using System.Threading.RateLimiting;

namespace Winnow.Web.Auth;

public static class LoginRateLimiting
{
    public const int Attempts = 5;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    /// <summary>At most 5 sign-in attempts per client per 15 minutes; everything else is unlimited (FR-031).</summary>
    public static IServiceCollection AddLoginRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                HttpMethods.IsPost(context.Request.Method) && context.Request.Path.Equals(AuthenticationSetup.LoginPath, StringComparison.OrdinalIgnoreCase)
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = Attempts, Window = Window, QueueLimit = 0 })
                    : RateLimitPartition.GetNoLimiter("unlimited"));
        });
}
