using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class TransactionAmountTests
{
    [Theory]
    [InlineData(0.01)]
    [InlineData(150.75)]
    [InlineData(10000000)]
    public void Accepts_positive_values_up_to_the_limit(decimal value)
    {
        var result = TransactionAmount.Create(value);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(Money.Create(value).Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_value_is_rejected(decimal value)
    {
        TransactionAmount.Create(value).Error.ShouldBe(TransactionErrors.InvalidAmount);
    }

    [Fact]
    public void Value_above_the_limit_is_rejected()
    {
        TransactionAmount.Create(10_000_000.01m).Error.ShouldBe(TransactionErrors.AmountExceedsLimit);
    }

    [Fact]
    public void More_than_two_decimal_places_is_rejected()
    {
        TransactionAmount.Create(0.001m).Error.ShouldBe(MoneyErrors.InvalidScale);
    }

    [Fact]
    public void Equality_is_by_value()
    {
        TransactionAmount.Create(10m).Value.ShouldBe(TransactionAmount.Create(10.00m).Value);
    }
}
