using CashFlow.Consolidation.Domain.Balances;

namespace CashFlow.Consolidation.UnitTests.Domain;

public sealed class BalancesTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateTimeOffset Updated = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    private static DailyBalance Day(int day, decimal credits, decimal debits) =>
        DailyBalance.Restore(AccountId, new DateOnly(2026, 10, day), credits, debits, 1, Updated);

    [Fact]
    public void Aggregate_net_and_sum()
    {
        var total = new BalanceAggregate(1000m, 300m).Add(new BalanceAggregate(50m, 20m));

        total.ShouldBe(new BalanceAggregate(1050m, 320m));
        total.Net.ShouldBe(730m);
        BalanceAggregate.Zero.Net.ShouldBe(0m);
    }

    [Fact]
    public void Daily_net_is_credits_minus_debits()
    {
        Day(1, 100m, 130m).Net.ShouldBe(-30m);
    }

    [Fact]
    public void Account_balance_combines_closed_days_and_same_day_entries()
    {
        var at = new DateTimeOffset(2026, 10, 29, 15, 0, 0, TimeSpan.Zero);

        var balance = AccountBalance.Of(AccountId, at, new BalanceAggregate(1000m, 300m), new BalanceAggregate(50m, 20m), Updated);

        balance.TotalCredits.ShouldBe(1050m);
        balance.TotalDebits.ShouldBe(320m);
        balance.Balance.ShouldBe(730m);
        balance.At.ShouldBe(at);
        balance.LastEntryAt.ShouldBe(Updated);
    }

    [Fact]
    public void Closing_balance_accumulates_from_the_opening_balance_in_date_order()
    {
        var statements = DailyBalanceStatement.Accumulate(
            new BalanceAggregate(500m, 100m),
            [Day(3, 0m, 50m), Day(1, 100m, 0m), Day(2, 10m, 30m)]);

        statements.Select(s => s.Day.Date.Day).ShouldBe([1, 2, 3]);
        statements.Select(s => s.ClosingBalance).ShouldBe([500m, 480m, 430m]);
    }

    [Fact]
    public void No_days_means_no_statements()
    {
        DailyBalanceStatement.Accumulate(new BalanceAggregate(500m, 100m), []).ShouldBeEmpty();
    }
}
