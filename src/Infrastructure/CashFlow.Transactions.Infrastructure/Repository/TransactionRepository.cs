using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CashFlow.Transactions.Infrastructure.Repository;

internal sealed class TransactionRepository : ITransactionRepository
{
    private readonly TransactionsDbContext _db;

    public TransactionRepository(TransactionsDbContext db)
    {
        _db = db;
    }

    public Task<Transaction?> GetByIdempotencyKeyAsync(Guid accountId, IdempotencyKey idempotencyKey, CancellationToken cancellationToken) =>
        _db.Transactions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.AccountId == accountId && t.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<Transaction?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Transaction>> ListByAccountAsync(
        Guid accountId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        TransactionCursor? after,
        int take,
        CancellationToken cancellationToken)
    {
        var query = _db.Transactions.AsNoTracking().Where(t => t.AccountId == accountId);
        if (from is not null)
        {
            var fromUtc = from.Value.ToUniversalTime();
            query = query.Where(t => t.OccurredAt >= fromUtc);
        }

        if (to is not null)
        {
            var toUtc = to.Value.ToUniversalTime();
            query = query.Where(t => t.OccurredAt <= toUtc);
        }

        // Keyset: continua estritamente depois do último item devolvido, na mesma ordem da consulta.
        // O Id desempata lançamentos com o mesmo instante, o que impede repetir ou pular itens.
        if (after is not null)
        {
            var occurredAt = after.Value.OccurredAt.ToUniversalTime();
            var id = after.Value.Id;
            query = query.Where(t => t.OccurredAt < occurredAt || (t.OccurredAt == occurredAt && t.Id < id));
        }

        return await query
            .OrderByDescending(t => t.OccurredAt)
            .ThenByDescending(t => t.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public void Add(Transaction transaction) => _db.Transactions.Add(transaction);
}
