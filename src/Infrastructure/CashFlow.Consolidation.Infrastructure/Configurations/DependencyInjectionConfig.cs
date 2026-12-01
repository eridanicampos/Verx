using CashFlow.BuildingBlocks.Infrastructure.Messaging;
using CashFlow.Consolidation.Domain.Shared;
using CashFlow.Consolidation.Infrastructure.Context;
using CashFlow.Consolidation.Infrastructure.Health;
using CashFlow.Consolidation.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Consolidation.Infrastructure.Configurations;

public static class DependencyInjectionConfig
{
    // Persistência e sua verificação de saúde: comum à API (leitura) e ao worker (projeção).
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Consolidation")
            ?? throw new InvalidOperationException("ConnectionStrings:Consolidation não configurada.");

        services.AddDbContext<ConsolidationDbContext>(options => options.UseNpgsql(
            connectionString,
            npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", ConsolidationDbContext.Schema);
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(2), errorCodesToAdd: null);
            }));

        services.AddScoped<IUnitOfWork, UnitOfWork.UnitOfWork>();

        services.AddHealthChecks()
            .AddDbContextCheck<ConsolidationDbContext>("postgres", tags: ["ready"]);

        return services;
    }

    // Worker: consome os eventos de Lançamentos no RabbitMQ. Requer AddInfrastructure e AddProjections.
    public static IServiceCollection AddEventConsumer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRabbitMqConnection<RabbitMqOptions>(configuration);
        services.AddSingleton<TransactionEventsConsumer>();
        services.AddHostedService(sp => sp.GetRequiredService<TransactionEventsConsumer>());

        services.AddHealthChecks()
            .AddCheck<ConsumerHealthCheck>("consumer", tags: ["ready"]);

        return services;
    }
}
