using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Transactions.Application.Transactions.Queries.ListTransactions;
using CashFlow.Transactions.Application.Transactions.Services;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.UnitTests.Support;
using NSubstitute;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class ListTransactionsQueryHandlerTests
{
    private static readonly Guid AccountId = Guid.NewGuid();

    private readonly ITransactionService _service = Substitute.For<ITransactionService>();
    private readonly ListTransactionsQueryHandler _handler;

    public ListTransactionsQueryHandlerTests()
    {
        _handler = new ListTransactionsQueryHandler(_service);
    }

    [Fact]
    public async Task Missing_page_size_uses_the_default_of_50()
    {
        _service.ListByAccountAsync(AccountId, null, null, Arg.Any<PageRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Transaction>([], 50, null));

        await _handler.HandleAsync(new ListTransactionsQuery(AccountId, null, null, null, null), CancellationToken.None);

        await _service.Received(1).ListByAccountAsync(
            AccountId,
            null,
            null,
            Arg.Is<PageRequest>(p => p.PageSize == 50 && p.Cursor == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Maps_the_page_keeping_size_and_cursor()
    {
        var transaction = Samples.Credit(Samples.OpenAccount(id: AccountId), 10m);
        _service.ListByAccountAsync(
                AccountId,
                Samples.Now,
                null,
                Arg.Is<PageRequest>(p => p.PageSize == 1 && p.Cursor == "abc"),
                Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Transaction>([transaction], 1, "next"));

        var result = await _handler.HandleAsync(new ListTransactionsQuery(AccountId, Samples.Now, null, 1, "abc"), CancellationToken.None);

        result.Value.Items.ShouldHaveSingleItem().Id.ShouldBe(transaction.Id);
        result.Value.PageSize.ShouldBe(1);
        result.Value.NextCursor.ShouldBe("next");
        result.Value.HasMore.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task Page_size_out_of_limits_is_rejected_without_calling_the_service(int pageSize)
    {
        var result = await _handler.HandleAsync(new ListTransactionsQuery(AccountId, null, null, pageSize, null), CancellationToken.None);

        result.Error!.Code.ShouldBe("pagination.invalid_page_size");
        await _service.DidNotReceiveWithAnyArgs().ListByAccountAsync(default, default, default, default!, default);
    }

    [Fact]
    public async Task Service_failure_is_propagated()
    {
        _service.ListByAccountAsync(AccountId, null, null, Arg.Any<PageRequest>(), Arg.Any<CancellationToken>())
            .Returns(AccountErrors.NotFound);

        var result = await _handler.HandleAsync(new ListTransactionsQuery(AccountId, null, null, null, null), CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.NotFound);
    }
}
