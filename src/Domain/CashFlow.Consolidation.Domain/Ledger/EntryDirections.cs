using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Consolidation.Domain.Ledger;

// Leitura da direção como ela chega no evento do produtor ("credit" / "debit", exatamente assim).
public static class EntryDirections
{
    public const string Credit = "credit";

    public const string Debit = "debit";

    public static Result<EntryDirection> Parse(string? value) => value switch
    {
        Credit => EntryDirection.Credit,
        Debit => EntryDirection.Debit,
        _ => LedgerErrors.UnknownDirection(value),
    };
}
