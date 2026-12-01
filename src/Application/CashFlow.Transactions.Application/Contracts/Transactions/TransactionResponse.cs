using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Application.Contracts.Transactions;

public sealed record TransactionResponse(
    Guid Id,
    Guid AccountId,
    string Type,
    decimal Amount,
    string? Description,
    decimal BalanceAfter,
    DateTimeOffset OccurredAt)
{
    public static TransactionResponse From(Transaction t) => new(
        t.Id,
        t.AccountId,
        t.Type.ToCode(),
        t.Amount.Amount,
        t.Description?.Value,
        t.BalanceAfter.Amount,
        t.OccurredAt);
}
