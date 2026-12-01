namespace CashFlow.Consolidation.IntegrationTests.Infrastructure;

public sealed record PagedDto<T>(IReadOnlyList<T> Items, int PageSize, string? NextCursor, bool HasMore);
