namespace CashFlow.Consolidation.IntegrationTests.Infrastructure;

public sealed record DailyDto(DateOnly Date, decimal TotalCredits, decimal TotalDebits, decimal Net, decimal ClosingBalance, int EntryCount);
