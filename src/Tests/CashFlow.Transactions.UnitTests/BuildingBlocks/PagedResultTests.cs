using System.Globalization;
using CashFlow.BuildingBlocks.Application.Pagination;

namespace CashFlow.Transactions.UnitTests.BuildingBlocks;

public sealed class PagedResultTests
{
    private static string CursorOf(int item) => "c" + item.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public void Extra_item_signals_next_page_and_is_not_returned()
    {
        var page = PagedResult.FromOverfetch([1, 2, 3], pageSize: 2, CursorOf);

        page.Items.ShouldBe([1, 2]);
        page.PageSize.ShouldBe(2);
        page.NextCursor.ShouldBe("c2");
        page.HasMore.ShouldBeTrue();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void Last_page_has_no_cursor(int count)
    {
        var page = PagedResult.FromOverfetch(Enumerable.Range(1, count).ToList(), pageSize: 2, CursorOf);

        page.Items.Count.ShouldBe(count);
        page.NextCursor.ShouldBeNull();
        page.HasMore.ShouldBeFalse();
    }

    [Fact]
    public void Map_converts_items_and_keeps_the_page_position()
    {
        var page = new PagedResult<int>([1, 2], 2, "next").Map(i => i * 10);

        page.Items.ShouldBe([10, 20]);
        page.PageSize.ShouldBe(2);
        page.NextCursor.ShouldBe("next");
    }
}
