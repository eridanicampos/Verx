using CashFlow.BuildingBlocks.Infrastructure.Messaging;
using CashFlow.Transactions.Application.Accounts.Services;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.Infrastructure.Context;
using CashFlow.Transactions.Infrastructure.Health;
using CashFlow.Transactions.Infrastructure.Messaging;
using CashFlow.Transactions.Infrastructure.Outbox;
using CashFlow.Transactions.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CashFlow.Transactions.Infrastructure.Configurations;

public static class DependencyInjectionConfig
{
    // Banco e sua verificação de saúde: comum à API e ao worker.
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Transactions")
            ?? throw new InvalidOperationException("ConnectionStrings:Transactions não configurada.");

        services.AddDbContext<TransactionsDbContext>(options => options.UseNpgsql(
            connectionString,
            npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "transactions");
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(2), errorCodesToAdd: null);
            }));

        services.AddHealthChecks()
            .AddDbContextCheck<TransactionsDbContext>("postgres", tags: ["ready"]);

        return services;
    }

    // API: grava lançamentos e eventos no outbox (tabela). Não conhece o broker.
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);

        services.AddScoped<IUnitOfWork, UnitOfWork.UnitOfWork>();
        services.AddScoped<IOutbox, EfOutbox>();

        services.AddOptions<PiiOptions>().Bind(configuration.GetSection(PiiOptions.SectionName));
        services.AddSingleton<IPiiProtector, AesGcmPiiProtector>();

        return services;
    }

    // Worker: lê o outbox e publica no RabbitMQ. Requer AddPersistence.
    public static IServiceCollection AddOutboxPublishing(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddRabbitMqConnection<RabbitMqOptions>(configuration);
        services.AddOptions<OutboxOptions>().Bind(configuration.GetSection(OutboxOptions.SectionName));
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.AddSingleton<OutboxProcessor>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxProcessor>());

        services.AddHealthChecks()
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: ["ready"])
            .AddCheck<OutboxBacklogHealthCheck>("outbox", tags: ["ready"]);

        return services;
    }
}
