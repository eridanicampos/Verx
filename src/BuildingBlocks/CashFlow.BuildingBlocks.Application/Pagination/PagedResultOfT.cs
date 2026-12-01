namespace CashFlow.BuildingBlocks.Application.Pagination;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int PageSize, string? NextCursor)
{
    public bool HasMore => NextCursor is not null;

    public PagedResult<TOut> Map<TOut>(Func<T, TOut> selector) =>
        new(Items.Select(selector).ToList(), PageSize, NextCursor);
}
