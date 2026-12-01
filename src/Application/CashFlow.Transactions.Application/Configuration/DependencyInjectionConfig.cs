using CashFlow.BuildingBlocks.Application.Configuration;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;
using CashFlow.Transactions.Application.Accounts.Queries.GetAccountById;
using CashFlow.Transactions.Application.Accounts.Services;
using CashFlow.Transactions.Application.Contracts.Accounts;
using CashFlow.Transactions.Application.Contracts.Transactions;
using CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;
using CashFlow.Transactions.Application.Transactions.Queries.ListTransactions;
using CashFlow.Transactions.Application.Transactions.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Transactions.Application.Configuration;

public static class DependencyInjectionConfig
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<RegisterTransactionCommandValidator>(ServiceLifetime.Singleton);
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ITransactionService, TransactionService>();

        services.AddCommandHandler<OpenAccountCommand, AccountResponse, OpenAccountCommandHandler>();
        services.AddCommandHandler<RegisterTransactionCommand, RegisterTransactionResponse, RegisterTransactionCommandHandler>();

        services.AddQueryHandler<GetAccountByIdQuery, AccountResponse, GetAccountByIdQueryHandler>();
        services.AddQueryHandler<ListTransactionsQuery, PagedResult<TransactionResponse>, ListTransactionsQueryHandler>();

        return services;
    }
}
