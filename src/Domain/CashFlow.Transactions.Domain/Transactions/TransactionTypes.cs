using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Transactions;

// Representação textual do tipo de lançamento usada nas bordas (API e eventos).
public static class TransactionTypes
{
    public const string Credit = "credit";

    public const string Debit = "debit";

    public static Result<TransactionType> Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        Credit => TransactionType.Credit,
        Debit => TransactionType.Debit,
        _ => TransactionErrors.InvalidType,
    };

    public static string ToCode(this TransactionType type) => type == TransactionType.Credit ? Credit : Debit;
}
