namespace CashFlow.Consolidation.Application.Messages;

public sealed record AccountOpenedMessage(Guid EventId, Guid AccountId, DateTimeOffset OccurredAt)
{
    public const string MessageType = "account.opened.v1";
}
