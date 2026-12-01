using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Consolidation.Application.Balances.Queries.GetBalanceAt;
using CashFlow.Consolidation.Application.Balances.Queries.GetDailyBalances;
using CashFlow.Consolidation.Application.Contracts.Balances;
using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using CashFlow.Consolidation.Domain.Shared;
using CashFlow.Consolidation.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Consolidation.IntegrationTests;

// Verifica a composição real de cada host: a API resolve as consultas; o worker, as projeções.
public sealed class CompositionTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private ConsolidationApiFactory _api = null!;
    private ConsolidationWorkerFactory _worker = null!;

    public CompositionTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        var database = await _infra.CreateDatabaseAsync();
        _api = new ConsolidationApiFactory(database);
        _worker = new ConsolidationWorkerFactory(database, _infra.RabbitMqUri);
    }

    public async ValueTask DisposeAsync()
    {
        await _worker.DisposeAsync();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Api_resolves_query_handlers_but_not_projections()
    {
        await using var scope = _api.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IQueryHandler<GetBalanceAtQuery, BalanceResponse>>().ShouldNotBeNull();
        sp.GetRequiredService<IQueryHandler<GetDailyBalancesQuery, PagedResult<DailyBalanceResponse>>>().ShouldNotBeNull();
        sp.GetService<IMessageDispatcher>().ShouldBeNull();
    }

    [Fact]
    public async Task Worker_resolves_projectors_and_dispatcher_but_not_query_handlers()
    {
        await using var scope = _worker.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IMessageProjector<TransactionRegisteredMessage>>().ShouldBeOfType<TransactionRegisteredProjector>();
        sp.GetRequiredService<IMessageProjector<AccountOpenedMessage>>().ShouldBeOfType<AccountOpenedProjector>();
        sp.GetRequiredService<IMessageDispatcher>().ShouldNotBeNull();
        sp.GetService<IQueryHandler<GetBalanceAtQuery, BalanceResponse>>().ShouldBeNull();
    }

    [Fact]
    public async Task Unit_of_work_exposes_repositories_sharing_the_same_instance()
    {
        await using var scope = _worker.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        unitOfWork.BalanceReadRepository.ShouldNotBeNull();
        unitOfWork.InboxRepository.ShouldNotBeNull();
        unitOfWork.LedgerEntryRepository.ShouldNotBeNull();
        unitOfWork.DailyBalanceRepository.ShouldNotBeNull();
        unitOfWork.ConsolidatedAccountRepository.ShouldNotBeNull();
        unitOfWork.BalanceReadRepository.ShouldBeSameAs(unitOfWork.BalanceReadRepository);
    }
}
