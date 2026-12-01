using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Ledger;

namespace CashFlow.Consolidation.UnitTests.Domain;

public sealed class ConsolidatedAccountTests
{
    [Fact]
    public void Opened_account_keeps_the_opening_instant_in_utc_and_has_no_entries()
    {
        var accountId = Guid.NewGuid();
        var openedAt = new DateTimeOffset(2026, 10, 29, 10, 0, 0, TimeSpan.FromHours(-3));

        var account = ConsolidatedAccount.Open(accountId, openedAt).Value;

        account.AccountId.ShouldBe(accountId);
        account.OpenedAt.ShouldBe(openedAt);
        account.OpenedAt.Offset.ShouldBe(TimeSpan.Zero);
        account.LastEntryAt.ShouldBeNull();
    }

    [Fact]
    public void Account_without_identifier_is_rejected()
    {
        ConsolidatedAccount.Open(Guid.Empty, DateTimeOffset.UnixEpoch).Error.ShouldBe(ConsolidatedAccountErrors.MissingIdentifier);
    }

    [Fact]
    public void Entry_marks_the_account_as_known_since_and_last_moved_at_its_instant()
    {
        var occurredAt = new DateTimeOffset(2026, 10, 29, 13, 0, 0, TimeSpan.Zero);
        var entry = LedgerEntry.Create(Guid.NewGuid(), Guid.NewGuid(), "credit", 1m, "BRL", occurredAt, occurredAt.AddSeconds(1)).Value;

        var account = ConsolidatedAccount.TouchedBy(entry);

        account.AccountId.ShouldBe(entry.AccountId);
        account.OpenedAt.ShouldBe(occurredAt);
        account.LastEntryAt.ShouldBe(occurredAt);
    }
}
