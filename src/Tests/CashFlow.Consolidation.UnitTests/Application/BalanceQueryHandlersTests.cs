using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Consolidation.Application.Balances.Queries.GetBalanceAt;
using CashFlow.Consolidation.Application.Balances.Queries.GetDailyBalances;
using CashFlow.Consolidation.Application.Balances.Services;
using CashFlow.Consolidation.Application.Contracts.Balances;
using CashFlow.Consolidation.Domain.Balances;
using NSubstitute;

namespace CashFlow.Consolidation.UnitTests.Application;

public sealed class BalanceQueryHandlersTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateOnly From = new(2026, 10, 1);
    private static readonly DateOnly To = new(2026, 10, 31);

    private readonly IBalanceService _service = Substitute.For<IBalanceService>();

    [Fact]
    public async Task Balance_is_mapped_to_the_response_marked_as_eventually_consistent()
    {
        var at = new DateTimeOffset(2026, 10, 29, 15, 0, 0, TimeSpan.Zero);
        _service.GetBalanceAtAsync(AccountId, at, Arg.Any<CancellationToken>())
            .Returns(new AccountBalance(AccountId, at, 1050m, 320m, at.AddHours(-1)));

        var result = await new GetBalanceAtQueryHandler(_service).HandleAsync(new GetBalanceAtQuery(AccountId, at), CancellationToken.None);

        result.Value.ShouldBe(new BalanceResponse(AccountId, at, 730m, 1050m, 320m, at.AddHours(-1), "eventual"));
    }

    [Fact]
    public async Task Balance_failure_is_propagated()
    {
        _service.GetBalanceAtAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(BalanceErrors.AccountNotFound);

        var result = await new GetBalanceAtQueryHandler(_service).HandleAsync(new GetBalanceAtQuery(AccountId, null), CancellationToken.None);

        result.Error.ShouldBe(BalanceErrors.AccountNotFound);
    }

    [Fact]
    public async Task Daily_balances_use_default_page_size_of_31_and_map_each_day()
    {
        var day = DailyBalance.Restore(AccountId, From, 100m, 30m, 4, DateTimeOffset.UnixEpoch);
        _service.GetDailyBalancesAsync(
                AccountId,
                DateRange.Create(From, To).Value,
                Arg.Is<PageRequest>(p => p.PageSize == 31 && p.Cursor == null),
                Arg.Any<CancellationToken>())
            .Returns(new PagedResult<DailyBalanceStatement>([new DailyBalanceStatement(day, 570m)], 31, "next"));

        var result = await new GetDailyBalancesQueryHandler(_service)
            .HandleAsync(new GetDailyBalancesQuery(AccountId, From, To, null, null), CancellationToken.None);

        result.Value.Items.ShouldHaveSingleItem().ShouldBe(new DailyBalanceResponse(From, 100m, 30m, 70m, 570m, 4));
        result.Value.PageSize.ShouldBe(31);
        result.Value.NextCursor.ShouldBe("next");
        result.Value.HasMore.ShouldBeTrue();
    }

    [Theory]
    [InlineData("2026-10-05", "2026-10-01")]
    [InlineData("2025-01-01", "2026-10-01")]
    public async Task Invalid_period_is_rejected_without_calling_the_service(string from, string to)
    {
        var query = new GetDailyBalancesQuery(AccountId, DateOnly.ParseExact(from, "yyyy-MM-dd"), DateOnly.ParseExact(to, "yyyy-MM-dd"), null, null);

        var result = await new GetDailyBalancesQueryHandler(_service).HandleAsync(query, CancellationToken.None);

        result.Error.ShouldBe(BalanceErrors.InvalidRange);
        await _service.DidNotReceiveWithAnyArgs().GetDailyBalancesAsync(default, default!, default!, default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(367)]
    public async Task Page_size_out_of_limits_is_rejected_without_calling_the_service(int pageSize)
    {
        var result = await new GetDailyBalancesQueryHandler(_service)
            .HandleAsync(new GetDailyBalancesQuery(AccountId, From, To, pageSize, null), CancellationToken.None);

        result.Error!.Code.ShouldBe("pagination.invalid_page_size");
        await _service.DidNotReceiveWithAnyArgs().GetDailyBalancesAsync(default, default!, default!, default);
    }
}
