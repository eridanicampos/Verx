using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.ServiceDefaults.RateLimiting;

public static class RateLimitingExtensions
{
    // Base comum: rejeição com 429 e cabeçalho Retry-After. As políticas são de cada serviço.
    public static IServiceCollection AddCashFlowRateLimiter(this IServiceCollection services, Action<RateLimiterOptions> configure)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                context.SetRetryAfterHeader();
                return ValueTask.CompletedTask;
            };

            configure(options);
        });
        return services;
    }

    public static void SetRetryAfterHeader(this OnRejectedContext context)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }
    }

    public static RateLimitPartition<string> TokenBucketPerSecond(string partitionKey, int tokensPerSecond, int burst) =>
        RateLimitPartition.GetTokenBucketLimiter(partitionKey, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = burst,
            TokensPerPeriod = tokensPerSecond,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });

    public static RateLimitPartition<string> FixedWindow(string partitionKey, int permitLimit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
        });

    public static string ClientIp(this HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // Cliente autenticado é limitado pelo "sub" do token; anônimo, pelo IP.
    public static string SubjectOrClientIp(this HttpContext http) =>
        http.User.FindFirst("sub")?.Value ?? http.ClientIp();
}
