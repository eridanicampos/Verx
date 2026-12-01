using CashFlow.ServiceDefaults.RateLimiting;

namespace CashFlow.Consolidation.Api.Configuration;

internal static class RateLimitingSetup
{
    public const string ReadsPolicy = "reads";

    public static IServiceCollection AddConsolidationRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitsPerSecond = configuration.GetValue("RateLimiting:ReadsPerSecondPerClient", 200);

        return services.AddCashFlowRateLimiter(options => options.AddPolicy(ReadsPolicy, http =>
            RateLimitingExtensions.TokenBucketPerSecond(http.SubjectOrClientIp(), permitsPerSecond, burst: permitsPerSecond * 2)));
    }
}
