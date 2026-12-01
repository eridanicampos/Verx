namespace CashFlow.Consolidation.Domain.Ledger;

public interface ILedgerEntryRepository
{
    Task<bool> TryAddAsync(LedgerEntry entry, CancellationToken cancellationToken);
}
