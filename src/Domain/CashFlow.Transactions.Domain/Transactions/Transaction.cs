using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.Domain.Transactions;

// Agregado imutável: nasce apenas em Account.Register e nunca é alterado depois de registrado.
public sealed class Transaction : AggregateRoot
{
    private Transaction()
    {
    }

    public Guid AccountId { get; private init; }

    public TransactionType Type { get; private init; }

    public Money Amount { get; private init; } = Money.Zero;

    public TransactionDescription? Description { get; private init; }

    public IdempotencyKey IdempotencyKey { get; private init; } = null!;

    public string RequestFingerprint { get; private init; } = string.Empty;

    public Money BalanceAfter { get; private init; } = Money.Zero;

    public DateTimeOffset OccurredAt { get; private init; }

    public Money SignedAmount => Type == TransactionType.Credit ? Amount : -Amount;

    public TransactionCursor Cursor => new(OccurredAt, Id);

    // A mesma Idempotency-Key só pode ser reapresentada com o mesmo conteúdo.
    public bool IsSameRequest(TransactionType type, TransactionAmount amount, TransactionDescription? description) =>
        string.Equals(RequestFingerprint, Fingerprint(AccountId, type, amount.Value, description), StringComparison.Ordinal);

    internal static Transaction Create(
        Guid id,
        Guid accountId,
        TransactionType type,
        TransactionAmount amount,
        TransactionDescription? description,
        IdempotencyKey idempotencyKey,
        Money balanceAfter,
        DateTimeOffset occurredAt) => new()
        {
            Id = id,
            AccountId = accountId,
            Type = type,
            Amount = amount.Value,
            Description = description,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = Fingerprint(accountId, type, amount.Value, description),
            BalanceAfter = balanceAfter,
            OccurredAt = occurredAt,
        };

    private static string Fingerprint(Guid accountId, TransactionType type, Money amount, TransactionDescription? description)
    {
        var canonical = string.Join(
            '|',
            accountId.ToString("N"),
            ((int)type).ToString(CultureInfo.InvariantCulture),
            amount.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            description?.Value ?? string.Empty);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
