namespace CashFlow.Consolidation.Application.Contracts.Balances;

public sealed record BalanceResponse(
    Guid AccountId,
    DateTimeOffset At,
    decimal Balance,
    decimal TotalCredits,
    decimal TotalDebits,
    DateTimeOffset? LastEntryAt,
    string Consistency = "eventual");
