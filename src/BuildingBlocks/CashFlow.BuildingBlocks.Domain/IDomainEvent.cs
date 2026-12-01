namespace CashFlow.BuildingBlocks.Domain;

public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
