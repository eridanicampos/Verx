using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Consolidation.Application.Balances.Services;
using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Balances;
using CashFlow.Consolidation.Domain.Shared;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace CashFlow.Consolidation.UnitTests.Application;

public sealed class BalanceServiceTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LastEntryAt = new(2026, 10, 28, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateRange October = DateRange.Create(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)).Value;

    private readonly IBalanceReadRepository _repo = Substitute.For<IBalanceReadRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly BalanceService _service;

    public BalanceServiceTests()
    {
        _uow.BalanceReadRepository.Returns(_repo);
        _repo.GetAccountAsync(AccountId, Arg.Any<CancellationToken>())
            .Returns(ConsolidatedAccount.Restore(AccountId, DateTimeOffset.UnixEpoch, LastEntryAt));
        _repo.SumDailyBeforeAsync(AccountId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(BalanceAggregate.Zero);
        _repo.SumEntriesOfDayUntilAsync(AccountId, Arg.Any<DateOnly>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(BalanceAggregate.Zero);
        _service = new BalanceService(_uow, new FakeTimeProvider(Now));
    }

    private static DailyBalance Day(int day, decimal credits, decimal debits) =>
        DailyBalance.Restore(AccountId, new DateOnly(2026, 10, day), credits, debits, 1, Now);

    private static PageRequest Page(int pageSize, string? cursor = null) => PageRequest.Create(pageSize, cursor, 31, 366).Value;

    [Fact]
    public async Task Balance_at_instant_combines_closed_days_and_intraday_entries()
    {
        var at = new DateTimeOffset(2026, 10, 29, 15, 0, 0, TimeSpan.Zero);
        _repo.SumDailyBeforeAsync(AccountId, new DateOnly(2026, 10, 29), Arg.Any<CancellationToken>()).Returns(new BalanceAggregate(1000m, 300m));
        _repo.SumEntriesOfDayUntilAsync(AccountId, new DateOnly(2026, 10, 29), at, Arg.Any<CancellationToken>()).Returns(new BalanceAggregate(50m, 20m));

        var result = await _service.GetBalanceAtAsync(AccountId, at, CancellationToken.None);

        result.Value.Balance.ShouldBe(730m);
        result.Value.TotalCredits.ShouldBe(1050m);
        result.Value.TotalDebits.ShouldBe(320m);
        result.Value.LastEntryAt.ShouldBe(LastEntryAt);
    }

    [Fact]
    public async Task Instant_with_offset_is_normalized_to_utc_business_date()
    {
        var at = new DateTimeOffset(2026, 10, 29, 22, 0, 0, TimeSpan.FromHours(-3));

        var result = await _service.GetBalanceAtAsync(AccountId, at, CancellationToken.None);

        result.Value.At.Offset.ShouldBe(TimeSpan.Zero);
        await _repo.Received(1).SumDailyBeforeAsync(AccountId, new DateOnly(2026, 10, 30), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Missing_instant_means_now()
    {
        var result = await _service.GetBalanceAtAsync(AccountId, null, CancellationToken.None);

        result.Value.At.ShouldBe(Now);
        await _repo.Received(1).SumEntriesOfDayUntilAsync(AccountId, new DateOnly(2026, 10, 29), Now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Balance_of_unknown_account_is_not_found()
    {
        var result = await _service.GetBalanceAtAsync(Guid.NewGuid(), null, CancellationToken.None);

        result.Error.ShouldBe(BalanceErrors.AccountNotFound);
    }

    [Fact]
    public async Task First_page_opens_with_the_balance_before_its_first_day_and_points_to_the_next()
    {
        _repo.ListDailyAsync(AccountId, October, null, 3, Arg.Any<CancellationToken>())
            .Returns([Day(5, 100m, 0m), Day(7, 0m, 50m), Day(9, 10m, 0m)]);
        _repo.SumDailyBeforeAsync(AccountId, new DateOnly(2026, 10, 5), Arg.Any<CancellationToken>()).Returns(new BalanceAggregate(500m, 100m));

        var result = await _service.GetDailyBalancesAsync(AccountId, October, Page(2), CancellationToken.None);

        result.Value.Items.Select(s => s.Day.Date.Day).ShouldBe([5, 7]);
        result.Value.Items.Select(s => s.ClosingBalance).ShouldBe([500m, 450m]);
        result.Value.PageSize.ShouldBe(2);
        result.Value.HasMore.ShouldBeTrue();
        PageCursor.TryDecode(result.Value.NextCursor, out DateOnly lastDate).ShouldBeTrue();
        lastDate.ShouldBe(new DateOnly(2026, 10, 7));
    }

    [Fact]
    public async Task Next_page_continues_after_the_cursor_with_the_same_running_balance()
    {
        var cursor = PageCursor.Encode(new DateOnly(2026, 10, 7));
        _repo.ListDailyAsync(AccountId, October, new DateOnly(2026, 10, 7), 3, Arg.Any<CancellationToken>())
            .Returns([Day(9, 10m, 0m)]);
        _repo.SumDailyBeforeAsync(AccountId, new DateOnly(2026, 10, 9), Arg.Any<CancellationToken>()).Returns(new BalanceAggregate(600m, 150m));

        var result = await _service.GetDailyBalancesAsync(AccountId, October, Page(2, cursor), CancellationToken.None);

        result.Value.Items.ShouldHaveSingleItem().ClosingBalance.ShouldBe(460m);
        result.Value.HasMore.ShouldBeFalse();
        result.Value.NextCursor.ShouldBeNull();
    }

    [Fact]
    public async Task Period_without_movement_is_an_empty_page_without_opening_balance_query()
    {
        _repo.ListDailyAsync(AccountId, October, null, 32, Arg.Any<CancellationToken>()).Returns([]);

        var result = await _service.GetDailyBalancesAsync(AccountId, October, Page(31), CancellationToken.None);

        result.Value.Items.ShouldBeEmpty();
        result.Value.HasMore.ShouldBeFalse();
        await _repo.DidNotReceiveWithAnyArgs().SumDailyBeforeAsync(default, default, default);
    }

    [Theory]
    [InlineData("não-é-cursor")]
    [InlineData("2026-09-30")]
    [InlineData("2026-11-01")]
    public async Task Malformed_cursor_or_cursor_outside_the_period_is_rejected_before_any_query(string cursorOrDate)
    {
        var cursor = DateOnly.TryParseExact(cursorOrDate, "yyyy-MM-dd", out var date) ? PageCursor.Encode(date) : cursorOrDate;

        var result = await _service.GetDailyBalancesAsync(AccountId, October, Page(10, cursor), CancellationToken.None);

        result.Error.ShouldBe(PaginationErrors.InvalidCursor);
        await _repo.DidNotReceiveWithAnyArgs().GetAccountAsync(default, default);
    }

    [Fact]
    public async Task Daily_balances_of_unknown_account_is_not_found()
    {
        var result = await _service.GetDailyBalancesAsync(Guid.NewGuid(), October, Page(10), CancellationToken.None);

        result.Error.ShouldBe(BalanceErrors.AccountNotFound);
    }
}
