using CashFlow.Consolidation.Domain.Balances;

namespace CashFlow.Consolidation.Application.Contracts.Balances;

public sealed record DailyBalanceResponse(
    DateOnly Date,
    decimal TotalCredits,
    decimal TotalDebits,
    decimal Net,
    decimal ClosingBalance,
    int EntryCount)
{
    public static DailyBalanceResponse From(DailyBalanceStatement statement) => new(
        statement.Day.Date,
        statement.Day.TotalCredits,
        statement.Day.TotalDebits,
        statement.Day.Net,
        statement.ClosingBalance,
        statement.Day.EntryCount);
}
