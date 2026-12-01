using CashFlow.ServiceDefaults.RateLimiting;

namespace CashFlow.Transactions.Api.Configuration;

internal static class RateLimitingSetup
{
    public const string WritesPolicy = "writes";

    public static IServiceCollection AddTransactionsRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitsPerSecond = configuration.GetValue("RateLimiting:WritesPerSecondPerClient", 100);

        return services.AddCashFlowRateLimiter(options => options.AddPolicy(WritesPolicy, http =>
            RateLimitingExtensions.TokenBucketPerSecond(http.SubjectOrClientIp(), permitsPerSecond, burst: permitsPerSecond * 2)));
    }
}
