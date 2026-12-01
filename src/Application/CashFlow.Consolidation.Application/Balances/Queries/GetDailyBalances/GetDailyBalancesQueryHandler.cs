using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Consolidation.Application.Balances.Services;
using CashFlow.Consolidation.Application.Contracts.Balances;
using CashFlow.Consolidation.Domain.Balances;

namespace CashFlow.Consolidation.Application.Balances.Queries.GetDailyBalances;

public sealed class GetDailyBalancesQueryHandler : IQueryHandler<GetDailyBalancesQuery, PagedResult<DailyBalanceResponse>>
{
    private readonly IBalanceService _service;

    public GetDailyBalancesQueryHandler(IBalanceService service)
    {
        _service = service;
    }

    public async Task<Result<PagedResult<DailyBalanceResponse>>> HandleAsync(
        GetDailyBalancesQuery query,
        CancellationToken cancellationToken)
    {
        var range = DateRange.Create(query.From, query.To);
        var page = PageRequest.Create(
            query.PageSize,
            query.Cursor,
            GetDailyBalancesQuery.DefaultPageSize,
            GetDailyBalancesQuery.MaxPageSize);
        if (Result.FirstError(range, page) is { } error)
        {
            return error;
        }

        var result = await _service.GetDailyBalancesAsync(query.AccountId, range.Value, page.Value, cancellationToken);

        return result.IsFailure ? result.Error! : result.Value.Map(DailyBalanceResponse.From);
    }
}
