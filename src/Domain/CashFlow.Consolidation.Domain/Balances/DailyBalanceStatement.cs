namespace CashFlow.Consolidation.Domain.Balances;

public sealed record DailyBalanceStatement(DailyBalance Day, decimal ClosingBalance)
{
    // Saldo de fechamento de cada dia = saldo de abertura (tudo o que veio antes do primeiro dia)
    // mais o movimento líquido acumulado, com os dias em ordem crescente.
    public static IReadOnlyList<DailyBalanceStatement> Accumulate(BalanceAggregate opening, IEnumerable<DailyBalance> days)
    {
        var running = opening.Net;
        var statements = new List<DailyBalanceStatement>();
        foreach (var day in days.OrderBy(d => d.Date))
        {
            running += day.Net;
            statements.Add(new DailyBalanceStatement(day, running));
        }

        return statements;
    }
}
