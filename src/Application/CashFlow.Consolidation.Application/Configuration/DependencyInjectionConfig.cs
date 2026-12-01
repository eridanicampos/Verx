using CashFlow.BuildingBlocks.Application.Configuration;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Consolidation.Application.Balances.Queries.GetBalanceAt;
using CashFlow.Consolidation.Application.Balances.Queries.GetDailyBalances;
using CashFlow.Consolidation.Application.Balances.Services;
using CashFlow.Consolidation.Application.Contracts.Balances;
using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CashFlow.Consolidation.Application.Configuration;

public static class DependencyInjectionConfig
{
    // API: consultas ao consolidado.
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IBalanceService, BalanceService>();
        services.AddQueryHandler<GetBalanceAtQuery, BalanceResponse, GetBalanceAtQueryHandler>();
        services.AddQueryHandler<GetDailyBalancesQuery, PagedResult<DailyBalanceResponse>, GetDailyBalancesQueryHandler>();
        return services;
    }

    // Worker: projeção dos eventos recebidos no modelo de leitura.
    public static IServiceCollection AddProjections(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IMessageProjector<TransactionRegisteredMessage>, TransactionRegisteredProjector>();
        services.AddScoped<IMessageProjector<AccountOpenedMessage>, AccountOpenedProjector>();
        services.AddScoped<IMessageDispatcher, MessageDispatcher>();
        return services;
    }
}
