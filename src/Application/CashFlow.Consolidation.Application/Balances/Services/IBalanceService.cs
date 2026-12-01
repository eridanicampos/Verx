using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Consolidation.Domain.Balances;

namespace CashFlow.Consolidation.Application.Balances.Services;

public interface IBalanceService
{
    Task<Result<AccountBalance>> GetBalanceAtAsync(Guid accountId, DateTimeOffset? at, CancellationToken cancellationToken);

    Task<Result<PagedResult<DailyBalanceStatement>>> GetDailyBalancesAsync(
        Guid accountId,
        DateRange range,
        PageRequest page,
        CancellationToken cancellationToken);
}
