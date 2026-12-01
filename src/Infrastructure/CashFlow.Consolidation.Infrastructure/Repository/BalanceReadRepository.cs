using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Balances;
using CashFlow.Consolidation.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CashFlow.Consolidation.Infrastructure.Repository;

internal sealed class BalanceReadRepository : IBalanceReadRepository
{
    private readonly ConsolidationDbContext _db;

    public BalanceReadRepository(ConsolidationDbContext db)
    {
        _db = db;
    }

    public Task<ConsolidatedAccount?> GetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        _db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountId == accountId, cancellationToken);

    public async Task<BalanceAggregate> SumDailyBeforeAsync(Guid accountId, DateOnly date, CancellationToken cancellationToken)
    {
        var sums = await _db.DailyBalances.AsNoTracking()
            .Where(d => d.AccountId == accountId && d.Date < date)
            .GroupBy(_ => 1)
            .Select(g => new { Credits = g.Sum(d => d.TotalCredits), Debits = g.Sum(d => d.TotalDebits) })
            .FirstOrDefaultAsync(cancellationToken);
        return sums is null ? BalanceAggregate.Zero : new BalanceAggregate(sums.Credits, sums.Debits);
    }

    public async Task<BalanceAggregate> SumEntriesOfDayUntilAsync(Guid accountId, DateOnly date, DateTimeOffset until, CancellationToken cancellationToken)
    {
        var sums = await _db.LedgerEntries.AsNoTracking()
            .Where(e => e.AccountId == accountId && e.BusinessDate == date && e.OccurredAt <= until)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Credits = g.Sum(e => e.SignedAmount > 0 ? e.SignedAmount : 0m),
                Debits = g.Sum(e => e.SignedAmount < 0 ? -e.SignedAmount : 0m),
            })
            .FirstOrDefaultAsync(cancellationToken);
        return sums is null ? BalanceAggregate.Zero : new BalanceAggregate(sums.Credits, sums.Debits);
    }

    public async Task<IReadOnlyList<DailyBalance>> ListDailyAsync(
        Guid accountId,
        DateRange range,
        DateOnly? after,
        int take,
        CancellationToken cancellationToken)
    {
        var from = range.From;
        var to = range.To;
        var query = _db.DailyBalances.AsNoTracking()
            .Where(d => d.AccountId == accountId && d.Date >= from && d.Date <= to);

        // Keyset: a chave primária (account_id, date) já dá a ordem e torna a data única por conta.
        if (after is not null)
        {
            var lastDate = after.Value;
            query = query.Where(d => d.Date > lastDate);
        }

        return await query.OrderBy(d => d.Date).Take(take).ToListAsync(cancellationToken);
    }
}
