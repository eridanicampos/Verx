using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.BuildingBlocks.Application.Pagination;

// Pedido de página por cursor (keyset): tamanho já validado e cursor opaco ainda não decodificado.
public sealed record PageRequest
{
    private PageRequest(int pageSize, string? cursor)
    {
        PageSize = pageSize;
        Cursor = cursor;
    }

    public int PageSize { get; }

    public string? Cursor { get; }

    public static Result<PageRequest> Create(int? pageSize, string? cursor, int defaultPageSize, int maxPageSize)
    {
        var size = pageSize ?? defaultPageSize;
        if (size < 1 || size > maxPageSize)
        {
            return PaginationErrors.InvalidPageSize(maxPageSize);
        }

        return new PageRequest(size, string.IsNullOrWhiteSpace(cursor) ? null : cursor);
    }
}
