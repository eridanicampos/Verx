using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Consolidation.Application.Contracts.Balances;

namespace CashFlow.Consolidation.Application.Balances.Queries.GetDailyBalances;

public sealed record GetDailyBalancesQuery(Guid AccountId, DateOnly From, DateOnly To, int? PageSize, string? Cursor)
    : IQuery<PagedResult<DailyBalanceResponse>>
{
    public const int DefaultPageSize = 31;

    public const int MaxPageSize = 366;
}
