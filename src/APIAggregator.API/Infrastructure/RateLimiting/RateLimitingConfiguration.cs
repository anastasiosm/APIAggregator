using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace APIAggregator.API.Infrastructure.RateLimiting;

/// <summary>
/// Limits how many requests each caller can make per minute, so nobody can use up our external API quotas.
/// </summary>
public static class RateLimitingConfiguration
{
    private const int DefaultRequestsPerMinute = 60;

    public static IServiceCollection AddRequestLimits(this IServiceCollection services, IConfiguration configuration)
    {
        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(GetCaller(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = configuration.GetValue("RateLimiting:RequestsPerMinute", DefaultRequestsPerMinute),
                    Window = TimeSpan.FromMinutes(1)
                }));

            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };
        });
    }

    // Users behind the same address do not share a limit. Without a valid token, the address is all we know
    private static string GetCaller(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } user
            ? $"user:{user}"
            : $"ip:{context.Connection.RemoteIpAddress}";
}
