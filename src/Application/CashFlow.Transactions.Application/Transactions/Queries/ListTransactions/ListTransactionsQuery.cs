using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Transactions.Application.Contracts.Transactions;

namespace CashFlow.Transactions.Application.Transactions.Queries.ListTransactions;

public sealed record ListTransactionsQuery(Guid AccountId, DateTimeOffset? From, DateTimeOffset? To, int? PageSize, string? Cursor)
    : IQuery<PagedResult<TransactionResponse>>
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 200;
}
