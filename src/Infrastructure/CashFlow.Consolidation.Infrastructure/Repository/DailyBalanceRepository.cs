using CashFlow.Consolidation.Domain.Balances;
using CashFlow.Consolidation.Domain.Ledger;
using CashFlow.Consolidation.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CashFlow.Consolidation.Infrastructure.Repository;

internal sealed class DailyBalanceRepository : IDailyBalanceRepository
{
    private readonly ConsolidationDbContext _db;

    public DailyBalanceRepository(ConsolidationDbContext db)
    {
        _db = db;
    }

    public Task ApplyAsync(LedgerEntry entry, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO consolidation.daily_balances (account_id, date, total_credits, total_debits, entry_count, updated_at)
            VALUES ({entry.AccountId}, {entry.BusinessDate}, {entry.Credit}, {entry.Debit}, 1, {now})
            ON CONFLICT (account_id, date) DO UPDATE SET
                total_credits = daily_balances.total_credits + EXCLUDED.total_credits,
                total_debits  = daily_balances.total_debits  + EXCLUDED.total_debits,
                entry_count   = daily_balances.entry_count + 1,
                updated_at    = EXCLUDED.updated_at
            """,
            cancellationToken);
}
