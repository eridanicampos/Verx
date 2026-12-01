using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Accounts;

public sealed record HolderName
{
    public const int MaxLength = 200;

    private HolderName(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<HolderName> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return AccountErrors.HolderNameRequired;
        }

        if (trimmed.Length > MaxLength)
        {
            return AccountErrors.HolderNameTooLong;
        }

        return new HolderName(trimmed);
    }

    public override string ToString() => Value;
}
