using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Application.Transactions.Services;

public interface ITransactionService
{
    Task<Result<TransactionRegistration>> RegisterAsync(
        Guid accountId,
        TransactionType type,
        TransactionAmount amount,
        TransactionDescription? description,
        IdempotencyKey idempotencyKey,
        CancellationToken cancellationToken);

    Task<Result<PagedResult<Transaction>>> ListByAccountAsync(
        Guid accountId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        PageRequest page,
        CancellationToken cancellationToken);
}
