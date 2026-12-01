namespace CashFlow.Transactions.IntegrationTests.Infrastructure;

public sealed record TransactionDto(Guid Id, Guid AccountId, string Type, decimal Amount, string? Description, decimal BalanceAfter, DateTimeOffset OccurredAt);
