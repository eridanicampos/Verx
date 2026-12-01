using CashFlow.Consolidation.Domain.Accounts;

namespace CashFlow.Consolidation.Domain.Balances;

public interface IBalanceReadRepository
{
    Task<ConsolidatedAccount?> GetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    Task<BalanceAggregate> SumDailyBeforeAsync(Guid accountId, DateOnly date, CancellationToken cancellationToken);

    Task<BalanceAggregate> SumEntriesOfDayUntilAsync(Guid accountId, DateOnly date, DateTimeOffset until, CancellationToken cancellationToken);

    // Dias com movimento dentro do período, em ordem crescente; "after" é o último dia da página anterior.
    Task<IReadOnlyList<DailyBalance>> ListDailyAsync(
        Guid accountId,
        DateRange range,
        DateOnly? after,
        int take,
        CancellationToken cancellationToken);
}
