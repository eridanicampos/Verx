namespace CashFlow.BuildingBlocks.Application.Pagination;

public static class PagedResult
{
    // O repositório busca pageSize + 1 itens: o item excedente só indica que existe próxima página
    // e o cursor aponta para o último item devolvido.
    public static PagedResult<T> FromOverfetch<T>(IReadOnlyList<T> fetched, int pageSize, Func<T, string> cursorOf)
    {
        if (fetched.Count <= pageSize)
        {
            return new PagedResult<T>(fetched, pageSize, null);
        }

        var items = fetched.Take(pageSize).ToList();
        return new PagedResult<T>(items, pageSize, cursorOf(items[^1]));
    }
}
