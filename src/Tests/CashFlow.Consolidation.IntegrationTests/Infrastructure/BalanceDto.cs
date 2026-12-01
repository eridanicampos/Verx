namespace CashFlow.Consolidation.IntegrationTests.Infrastructure;

public sealed record BalanceDto(Guid AccountId, DateTimeOffset At, decimal Balance, decimal TotalCredits, decimal TotalDebits, DateTimeOffset? LastEntryAt);
