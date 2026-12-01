using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class OverdraftLimitTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(500.5)]
    [InlineData(1000000)]
    public void Accepts_values_from_zero_to_one_million(decimal value)
    {
        OverdraftLimit.Create(value).Value.Value.Amount.ShouldBe(value);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1000000.01)]
    public void Out_of_range_is_rejected(decimal value)
    {
        OverdraftLimit.Create(value).Error.ShouldBe(AccountErrors.InvalidOverdraft);
    }

    [Fact]
    public void More_than_two_decimal_places_is_rejected()
    {
        OverdraftLimit.Create(10.001m).Error.ShouldBe(MoneyErrors.InvalidScale);
    }

    [Fact]
    public void Covers_balances_down_to_the_negative_limit()
    {
        var limit = OverdraftLimit.Create(50m).Value;

        limit.Covers(Money.Create(-50m).Value).ShouldBeTrue();
        limit.Covers(Money.Create(-50.01m).Value).ShouldBeFalse();
        OverdraftLimit.None.Covers(Money.Zero).ShouldBeTrue();
    }

    [Fact]
    public void Equality_is_by_value()
    {
        OverdraftLimit.Create(50m).Value.ShouldBe(OverdraftLimit.Create(50.00m).Value);
    }
}
