namespace CashFlow.Consolidation.Application.Messages;

public sealed record TransactionRegisteredMessage(
    Guid EventId,
    Guid TransactionId,
    Guid AccountId,
    string Type,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAt)
{
    public const string MessageType = "transaction.registered.v1";
}
