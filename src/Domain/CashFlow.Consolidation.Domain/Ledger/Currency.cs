using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Consolidation.Domain.Ledger;

// Moeda aceita pela consolidação. Os saldos são somados sem conversão, logo só há uma moeda suportada.
public sealed record Currency
{
    private static readonly string[] Supported = ["BRL"];

    private Currency(string code)
    {
        Code = code;
    }

    public static Currency Brl { get; } = new("BRL");

    public string Code { get; }

    public static Result<Currency> Create(string? code)
    {
        if (code is null || !Supported.Contains(code, StringComparer.Ordinal))
        {
            return LedgerErrors.UnsupportedCurrency(code);
        }

        return new Currency(code);
    }

    public override string ToString() => Code;
}
