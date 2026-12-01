using CashFlow.Consolidation.Domain.Ledger;

namespace CashFlow.Consolidation.UnitTests.Domain;

public sealed class CurrencyTests
{
    [Fact]
    public void Brl_is_supported()
    {
        var result = Currency.Create("BRL");

        result.Value.Code.ShouldBe("BRL");
        result.Value.ShouldBe(Currency.Brl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("USD")]
    [InlineData("brl")]
    public void Other_currencies_are_rejected(string? code)
    {
        var error = Currency.Create(code).Error!;

        error.Code.ShouldBe("ledger.unsupported_currency");
        error.Message.ShouldBe($"Moeda não suportada: {code}.");
    }
}
