using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Accounts;

public sealed record AccountOpened(Guid AccountId, DateTimeOffset OccurredAt) : IDomainEvent;
