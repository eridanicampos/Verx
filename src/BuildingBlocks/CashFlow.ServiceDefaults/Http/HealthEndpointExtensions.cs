using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;

namespace CashFlow.ServiceDefaults.Http;

public static class HealthEndpointExtensions
{
    public const string ReadyTag = "ready";

    // live: o processo responde (sem dependências). ready: verificações marcadas com a tag "ready".
    public static IEndpointRouteBuilder MapCashFlowHealthChecks(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous()
            .DisableRateLimiting();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(ReadyTag) })
            .AllowAnonymous()
            .DisableRateLimiting();
        return app;
    }
}
