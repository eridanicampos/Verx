using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Transactions;

public sealed record TransactionDescription
{
    public const int MaxLength = 250;

    private TransactionDescription(string value)
    {
        Value = value;
    }

    public string Value { get; }

    // A descrição é opcional: texto ausente ou em branco resulta em nulo, não em erro.
    public static Result<TransactionDescription?> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return Result.Success<TransactionDescription?>(null);
        }

        if (trimmed.Length > MaxLength)
        {
            return TransactionErrors.DescriptionTooLong;
        }

        return new TransactionDescription(trimmed);
    }

    public override string ToString() => Value;
}
