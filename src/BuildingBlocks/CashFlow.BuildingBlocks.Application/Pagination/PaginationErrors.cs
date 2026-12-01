using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.BuildingBlocks.Application.Pagination;

public static class PaginationErrors
{
    public static readonly Error InvalidCursor =
        Error.Validation("pagination.invalid_cursor", "Cursor de paginação inválido.");

    public static Error InvalidPageSize(int maxPageSize) =>
        Error.Validation("pagination.invalid_page_size", $"pageSize deve estar entre 1 e {maxPageSize}.");
}
