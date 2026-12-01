using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.Domain.Transactions;

public sealed record TransactionRegistered(
    Guid TransactionId,
    Guid AccountId,
    TransactionType Type,
    Money Amount,
    DateTimeOffset OccurredAt) : IDomainEvent;
