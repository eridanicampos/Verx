using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CashFlow.BuildingBlocks.Infrastructure.Messaging;

public static class RabbitMqServiceCollectionExtensions
{
    // Registra as opções do serviço (seção "RabbitMq") e uma única conexão compartilhada no processo.
    public static IServiceCollection AddRabbitMqConnection<TOptions>(this IServiceCollection services, IConfiguration configuration)
        where TOptions : RabbitMqConnectionOptions
    {
        services.AddOptions<TOptions>().Bind(configuration.GetSection(RabbitMqConnectionOptions.SectionName));
        services.AddSingleton(sp => new RabbitMqConnection(sp.GetRequiredService<IOptions<TOptions>>()));
        return services;
    }
}
