using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Consolidation.Domain.Balances;

// Período de consulta do consolidado diário, com as duas datas incluídas.
public sealed record DateRange
{
    public const int MaxDays = 366;

    private DateRange(DateOnly from, DateOnly to)
    {
        From = from;
        To = to;
    }

    public DateOnly From { get; }

    public DateOnly To { get; }

    public static Result<DateRange> Create(DateOnly from, DateOnly to)
    {
        if (from > to || to.DayNumber - from.DayNumber > MaxDays)
        {
            return BalanceErrors.InvalidRange;
        }

        return new DateRange(from, to);
    }

    public bool Contains(DateOnly date) => date >= From && date <= To;
}
