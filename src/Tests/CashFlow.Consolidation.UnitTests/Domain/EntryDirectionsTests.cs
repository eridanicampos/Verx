using CashFlow.Consolidation.Domain.Ledger;

namespace CashFlow.Consolidation.UnitTests.Domain;

public sealed class EntryDirectionsTests
{
    [Theory]
    [InlineData("credit", EntryDirection.Credit)]
    [InlineData("debit", EntryDirection.Debit)]
    public void Direction_is_read_as_published_by_the_producer(string value, EntryDirection expected)
    {
        EntryDirections.Parse(value).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("transfer")]
    [InlineData("CREDIT")]
    public void Anything_else_is_rejected(string? value)
    {
        var error = EntryDirections.Parse(value).Error!;

        error.Code.ShouldBe("ledger.unknown_direction");
        error.Message.ShouldBe($"Tipo de lançamento desconhecido: {value}.");
    }
}
