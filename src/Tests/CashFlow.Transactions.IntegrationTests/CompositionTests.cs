using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;
using CashFlow.Transactions.Application.Accounts.Queries.GetAccountById;
using CashFlow.Transactions.Application.Contracts.Accounts;
using CashFlow.Transactions.Application.Contracts.Transactions;
using CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;
using CashFlow.Transactions.Application.Transactions.Queries.ListTransactions;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Transactions.IntegrationTests;

// Verifica a composição real (container da própria API): registros de aplicação e infraestrutura.
public sealed class CompositionTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private TransactionsApiFactory _factory = null!;

    public CompositionTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _factory = new TransactionsApiFactory(await _infra.CreateDatabaseAsync());
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Handlers_are_resolvable()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<ICommandHandler<OpenAccountCommand, AccountResponse>>().ShouldNotBeNull();
        sp.GetRequiredService<ICommandHandler<RegisterTransactionCommand, RegisterTransactionResponse>>().ShouldNotBeNull();
        sp.GetRequiredService<IQueryHandler<GetAccountByIdQuery, AccountResponse>>().ShouldNotBeNull();
        sp.GetRequiredService<IQueryHandler<ListTransactionsQuery, PagedResult<TransactionResponse>>>().ShouldNotBeNull();
    }

    [Fact]
    public async Task Unit_of_work_exposes_repositories_sharing_the_same_instance()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        unitOfWork.AccountRepository.ShouldNotBeNull();
        unitOfWork.TransactionRepository.ShouldNotBeNull();
        unitOfWork.AccountRepository.ShouldBeSameAs(unitOfWork.AccountRepository);
        unitOfWork.TransactionRepository.ShouldBeSameAs(unitOfWork.TransactionRepository);
    }
}
