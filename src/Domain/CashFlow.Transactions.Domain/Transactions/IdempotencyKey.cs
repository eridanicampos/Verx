using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Transactions;

public sealed record IdempotencyKey
{
    public const int MaxLength = 100;

    private IdempotencyKey(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<IdempotencyKey> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return TransactionErrors.IdempotencyKeyRequired;
        }

        if (value.Length > MaxLength)
        {
            return TransactionErrors.IdempotencyKeyTooLong;
        }

        if (!value.All(IsAllowed))
        {
            return TransactionErrors.IdempotencyKeyInvalid;
        }

        return new IdempotencyKey(value);
    }

    public override string ToString() => Value;

    private static bool IsAllowed(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or ':' or '.';
}
