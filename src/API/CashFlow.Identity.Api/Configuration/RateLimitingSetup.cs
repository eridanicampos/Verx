using CashFlow.ServiceDefaults.RateLimiting;

namespace CashFlow.Identity.Api.Configuration;

internal static class RateLimitingSetup
{
    public const string LoginPolicy = "login";

    public static IServiceCollection AddLoginRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var loginPermits = configuration.GetValue("RateLimiting:LoginPerMinutePerIp", 10);

        return services.AddCashFlowRateLimiter(options => options.AddPolicy(LoginPolicy, http =>
            RateLimitingExtensions.FixedWindow(http.ClientIp(), loginPermits, TimeSpan.FromMinutes(1))));
    }
}
