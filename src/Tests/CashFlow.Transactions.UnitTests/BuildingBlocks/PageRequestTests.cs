using CashFlow.BuildingBlocks.Application.Pagination;

namespace CashFlow.Transactions.UnitTests.BuildingBlocks;

public sealed class PageRequestTests
{
    [Fact]
    public void Missing_page_size_uses_the_default()
    {
        var page = PageRequest.Create(null, null, defaultPageSize: 50, maxPageSize: 200).Value;

        page.PageSize.ShouldBe(50);
        page.Cursor.ShouldBeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Page_size_within_limits_is_accepted(int pageSize)
    {
        PageRequest.Create(pageSize, "abc", 50, 200).Value.PageSize.ShouldBe(pageSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(201)]
    public void Page_size_out_of_limits_is_rejected(int pageSize)
    {
        var result = PageRequest.Create(pageSize, null, 50, 200);

        result.Error!.Code.ShouldBe("pagination.invalid_page_size");
        result.Error.Message.ShouldContain("200");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_cursor_means_first_page(string cursor)
    {
        PageRequest.Create(10, cursor, 50, 200).Value.Cursor.ShouldBeNull();
    }

    [Fact]
    public void Cursor_is_kept_opaque()
    {
        PageRequest.Create(10, "qualquer-coisa", 50, 200).Value.Cursor.ShouldBe("qualquer-coisa");
    }
}
