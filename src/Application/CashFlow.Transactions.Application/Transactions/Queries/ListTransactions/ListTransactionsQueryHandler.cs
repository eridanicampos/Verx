using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.Contracts.Transactions;
using CashFlow.Transactions.Application.Transactions.Services;

namespace CashFlow.Transactions.Application.Transactions.Queries.ListTransactions;

public sealed class ListTransactionsQueryHandler : IQueryHandler<ListTransactionsQuery, PagedResult<TransactionResponse>>
{
    private readonly ITransactionService _service;

    public ListTransactionsQueryHandler(ITransactionService service)
    {
        _service = service;
    }

    public async Task<Result<PagedResult<TransactionResponse>>> HandleAsync(
        ListTransactionsQuery query,
        CancellationToken cancellationToken)
    {
        var page = PageRequest.Create(
            query.PageSize,
            query.Cursor,
            ListTransactionsQuery.DefaultPageSize,
            ListTransactionsQuery.MaxPageSize);
        if (page.IsFailure)
        {
            return page.Error!;
        }

        var result = await _service.ListByAccountAsync(query.AccountId, query.From, query.To, page.Value, cancellationToken);

        return result.IsFailure ? result.Error! : result.Value.Map(TransactionResponse.From);
    }
}
