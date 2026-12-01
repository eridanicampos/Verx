using CashFlow.Consolidation.Domain.Ledger;

namespace CashFlow.Consolidation.Domain.Balances;

public interface IDailyBalanceRepository
{
    Task ApplyAsync(LedgerEntry entry, DateTimeOffset now, CancellationToken cancellationToken);
}
