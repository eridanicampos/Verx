namespace CashFlow.Transactions.Domain.Transactions;

public interface ITransactionRepository
{
    Task<Transaction?> GetByIdempotencyKeyAsync(Guid accountId, IdempotencyKey idempotencyKey, CancellationToken cancellationToken);

    Task<Transaction?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    // Extrato em ordem OccurredAt desc, Id desc; "after" é o último item da página anterior.
    Task<IReadOnlyList<Transaction>> ListByAccountAsync(
        Guid accountId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        TransactionCursor? after,
        int take,
        CancellationToken cancellationToken);

    void Add(Transaction transaction);
}
