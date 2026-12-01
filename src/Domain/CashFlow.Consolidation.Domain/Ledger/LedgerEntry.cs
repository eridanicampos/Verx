using CashFlow.BuildingBlocks.Domain;
using CashFlow.Consolidation.Domain.Shared;

namespace CashFlow.Consolidation.Domain.Ledger;

public sealed class LedgerEntry
{
    private LedgerEntry()
    {
    }

    public Guid TransactionId { get; private set; }

    public Guid AccountId { get; private set; }

    public decimal SignedAmount { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public DateOnly BusinessDate { get; private set; }

    public DateTimeOffset ProjectedAt { get; private set; }

    public decimal Credit => SignedAmount > 0 ? SignedAmount : 0m;

    public decimal Debit => SignedAmount < 0 ? -SignedAmount : 0m;

    // Recebe os dados como chegam do produtor: é aqui que um lançamento inconsistente é recusado.
    public static Result<LedgerEntry> Create(
        Guid transactionId,
        Guid accountId,
        string? direction,
        decimal amount,
        string? currency,
        DateTimeOffset occurredAt,
        DateTimeOffset projectedAt)
    {
        if (transactionId == Guid.Empty || accountId == Guid.Empty)
        {
            return LedgerErrors.MissingIdentifiers;
        }

        if (amount <= 0)
        {
            return LedgerErrors.InvalidAmount(amount);
        }

        var parsedCurrency = Currency.Create(currency);
        var parsedDirection = EntryDirections.Parse(direction);
        if (Result.FirstError(parsedCurrency, parsedDirection) is { } error)
        {
            return error;
        }

        return new LedgerEntry
        {
            TransactionId = transactionId,
            AccountId = accountId,
            SignedAmount = parsedDirection.Value == EntryDirection.Credit ? amount : -amount,
            OccurredAt = occurredAt.ToUniversalTime(),
            BusinessDate = BusinessCalendar.DateOf(occurredAt),
            ProjectedAt = projectedAt,
        };
    }
}
