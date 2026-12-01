using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.ServiceDefaults.Hosting;

public static class ForwardedHeadersExtensions
{
    // Os serviços só são alcançáveis pela rede interna (gateway / Front Door), por isso qualquer
    // proxy é aceito; o que limita a confiança é a quantidade de saltos (ForwardLimit).
    public static IServiceCollection AddCashFlowForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = configuration.GetValue("ForwardedHeaders:ForwardLimit", 1);
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
        return services;
    }
}
