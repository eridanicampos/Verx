namespace CashFlow.Consolidation.Domain.Balances;

public sealed record AccountBalance(
    Guid AccountId,
    DateTimeOffset At,
    decimal TotalCredits,
    decimal TotalDebits,
    DateTimeOffset? LastEntryAt)
{
    public decimal Balance => TotalCredits - TotalDebits;

    // Posição em um instante = dias já fechados + lançamentos do próprio dia até o instante.
    public static AccountBalance Of(
        Guid accountId,
        DateTimeOffset at,
        BalanceAggregate closedDays,
        BalanceAggregate sameDayUntilInstant,
        DateTimeOffset? lastEntryAt)
    {
        var total = closedDays.Add(sameDayUntilInstant);
        return new AccountBalance(accountId, at, total.Credits, total.Debits, lastEntryAt);
    }
}
