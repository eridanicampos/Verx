using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class MoneyTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(10.5)]
    [InlineData(-99.99)]
    public void Accepts_up_to_two_decimal_places_including_negative_values(decimal amount)
    {
        var result = Money.Create(amount);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Amount.ShouldBe(amount);
        result.Value.Currency.ShouldBe("BRL");
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(10.555)]
    public void More_than_two_decimal_places_is_rejected(decimal amount)
    {
        Money.Create(amount).Error.ShouldBe(MoneyErrors.InvalidScale);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("brl")]
    [InlineData(null)]
    public void Unsupported_currency_is_rejected(string? currency)
    {
        Money.Create(10m, currency).Error.ShouldBe(MoneyErrors.UnsupportedCurrency);
    }

    [Fact]
    public void Equality_is_by_value()
    {
        Money.Create(10m).Value.ShouldBe(Money.Create(10.00m).Value);
        Money.Create(10m).Value.GetHashCode().ShouldBe(Money.Create(10.00m).Value.GetHashCode());
        Money.Create(10m).Value.ShouldNotBe(Money.Create(10.01m).Value);
    }

    [Fact]
    public void Arithmetic_returns_new_values()
    {
        var ten = Money.Create(10m).Value;
        var three = Money.Create(3.5m).Value;

        (ten + three).Amount.ShouldBe(13.5m);
        (ten - three).Amount.ShouldBe(6.5m);
        (-ten).Amount.ShouldBe(-10m);
        ten.Amount.ShouldBe(10m);
    }

    [Fact]
    public void Sign_is_exposed()
    {
        Money.Zero.IsNegative.ShouldBeFalse();
        Money.Zero.IsPositive.ShouldBeFalse();
        Money.Create(-0.01m).Value.IsNegative.ShouldBeTrue();
        Money.Create(0.01m).Value.IsPositive.ShouldBeTrue();
    }
}
