using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Consolidation.Domain.Balances;
using CashFlow.Consolidation.Domain.Shared;

namespace CashFlow.Consolidation.Application.Balances.Services;

public sealed class BalanceService : IBalanceService
{
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;

    public BalanceService(IUnitOfWork uow, TimeProvider clock)
    {
        _uow = uow;
        _clock = clock;
    }

    public async Task<Result<AccountBalance>> GetBalanceAtAsync(Guid accountId, DateTimeOffset? at, CancellationToken cancellationToken)
    {
        var account = await _uow.BalanceReadRepository.GetAccountAsync(accountId, cancellationToken);
        if (account is null)
        {
            return BalanceErrors.AccountNotFound;
        }

        var instant = (at ?? _clock.GetUtcNow()).ToUniversalTime();
        var day = BusinessCalendar.DateOf(instant);

        var closedDays = await _uow.BalanceReadRepository.SumDailyBeforeAsync(accountId, day, cancellationToken);
        var sameDay = await _uow.BalanceReadRepository.SumEntriesOfDayUntilAsync(accountId, day, instant, cancellationToken);

        return AccountBalance.Of(accountId, instant, closedDays, sameDay, account.LastEntryAt);
    }

    public async Task<Result<PagedResult<DailyBalanceStatement>>> GetDailyBalancesAsync(
        Guid accountId,
        DateRange range,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        DateOnly? after = null;
        if (page.Cursor is not null)
        {
            if (!PageCursor.TryDecode(page.Cursor, out DateOnly lastDate) || !range.Contains(lastDate))
            {
                return PaginationErrors.InvalidCursor;
            }

            after = lastDate;
        }

        if (await _uow.BalanceReadRepository.GetAccountAsync(accountId, cancellationToken) is null)
        {
            return BalanceErrors.AccountNotFound;
        }

        var fetched = await _uow.BalanceReadRepository.ListDailyAsync(accountId, range, after, page.PageSize + 1, cancellationToken);
        var days = PagedResult.FromOverfetch(fetched, page.PageSize, d => PageCursor.Encode(d.Date));
        if (days.Items.Count == 0)
        {
            return new PagedResult<DailyBalanceStatement>([], page.PageSize, null);
        }

        // O saldo de abertura da página soma tudo o que veio antes do seu primeiro dia, de modo que
        // o saldo de fechamento é o mesmo em qualquer página.
        var opening = await _uow.BalanceReadRepository.SumDailyBeforeAsync(accountId, days.Items[0].Date, cancellationToken);
        var statements = DailyBalanceStatement.Accumulate(opening, days.Items);

        return new PagedResult<DailyBalanceStatement>(statements, days.PageSize, days.NextCursor);
    }
}
