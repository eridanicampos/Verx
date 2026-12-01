using System.Threading.RateLimiting;
using CashFlow.ServiceDefaults.RateLimiting;

namespace CashFlow.Gateway;

internal static class GatewayRateLimiting
{
    public const string AuthPolicy = "auth";

    public static IServiceCollection AddGatewayRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var perIp = configuration.GetValue("RateLimiting:RequestsPerSecondPerIp", 100);
        var burst = configuration.GetValue("RateLimiting:BurstPerIp", 200);
        var authPerMinute = configuration.GetValue("RateLimiting:AuthRequestsPerMinutePerIp", 20);

        return services.AddCashFlowRateLimiter(options =>
        {
            options.OnRejected = async (context, ct) =>
            {
                context.SetRetryAfterHeader();
                context.HttpContext.Response.ContentType = "application/problem+json";
                await context.HttpContext.Response.WriteAsync(
                    """{"title":"rate_limit.exceeded","status":429,"detail":"Muitas requisições. Tente novamente mais tarde."}""",
                    ct);
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                RateLimitingExtensions.TokenBucketPerSecond(http.ClientIp(), perIp, burst));

            options.AddPolicy(AuthPolicy, http =>
                RateLimitingExtensions.FixedWindow(http.ClientIp(), authPerMinute, TimeSpan.FromMinutes(1)));
        });
    }
}
