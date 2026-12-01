namespace CashFlow.Consolidation.Domain.Balances;

public sealed record BalanceAggregate(decimal Credits, decimal Debits)
{
    public static BalanceAggregate Zero { get; } = new(0m, 0m);

    public decimal Net => Credits - Debits;

    public BalanceAggregate Add(BalanceAggregate other) => new(Credits + other.Credits, Debits + other.Debits);
}
