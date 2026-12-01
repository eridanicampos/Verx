using CashFlow.Consolidation.Domain.Balances;

namespace CashFlow.Consolidation.UnitTests.Domain;

public sealed class DateRangeTests
{
    private static readonly DateOnly Start = new(2026, 10, 1);

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(366)]
    public void Accepts_from_a_single_day_up_to_366_days(int days)
    {
        var result = DateRange.Create(Start, Start.AddDays(days));

        result.IsSuccess.ShouldBeTrue();
        result.Value.From.ShouldBe(Start);
        result.Value.To.ShouldBe(Start.AddDays(days));
    }

    [Fact]
    public void From_after_to_is_rejected()
    {
        DateRange.Create(Start.AddDays(1), Start).Error.ShouldBe(BalanceErrors.InvalidRange);
    }

    [Fact]
    public void More_than_366_days_is_rejected()
    {
        DateRange.Create(Start, Start.AddDays(367)).Error.ShouldBe(BalanceErrors.InvalidRange);
    }

    [Fact]
    public void Both_ends_are_part_of_the_range()
    {
        var range = DateRange.Create(Start, Start.AddDays(2)).Value;

        range.Contains(Start).ShouldBeTrue();
        range.Contains(Start.AddDays(2)).ShouldBeTrue();
        range.Contains(Start.AddDays(-1)).ShouldBeFalse();
        range.Contains(Start.AddDays(3)).ShouldBeFalse();
    }

    [Fact]
    public void Equality_is_by_value()
    {
        DateRange.Create(Start, Start.AddDays(2)).Value.ShouldBe(DateRange.Create(Start, Start.AddDays(2)).Value);
        DateRange.Create(Start, Start.AddDays(2)).Value.ShouldNotBe(DateRange.Create(Start, Start.AddDays(3)).Value);
    }
}
