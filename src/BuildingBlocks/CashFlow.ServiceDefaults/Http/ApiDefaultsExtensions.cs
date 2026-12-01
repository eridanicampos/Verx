using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.ServiceDefaults.Http;

public static class ApiDefaultsExtensions
{
    public const string MalformedRequestCode = "request.malformed";

    public static IServiceCollection AddApiDefaults(this IServiceCollection services, IConfiguration configuration)
    {
        // Erro de binding (JSON malformado, parâmetro de tipo errado) responde 400 em qualquer
        // ambiente; por padrão o ASP.NET Core lança exceção em Development e a resposta viraria 500.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            if (problem.Status == StatusCodes.Status400BadRequest && !problem.Extensions.ContainsKey("code"))
            {
                problem.Extensions["code"] = MalformedRequestCode;
            }
        });
        services.AddOpenApi();
        services.AddCashFlowForwardedHeaders(configuration);
        return services;
    }

    // Pipeline padrão das APIs de recursos protegidas por JWT. Os endpoints do serviço são
    // mapeados depois desta chamada.
    public static WebApplication UseApiDefaults(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseSecurityHeaders(o => o.ForJsonApi());
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapOpenApiInDevelopment();
        app.MapCashFlowHealthChecks();
        return app;
    }
}
