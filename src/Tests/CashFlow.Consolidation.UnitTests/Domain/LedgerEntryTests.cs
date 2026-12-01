using CashFlow.BuildingBlocks.Domain;
using CashFlow.Consolidation.Domain.Ledger;

namespace CashFlow.Consolidation.UnitTests.Domain;

public sealed class LedgerEntryTests
{
    private static readonly Guid TransactionId = Guid.NewGuid();
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateTimeOffset OccurredAt = new(2026, 10, 29, 22, 30, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset ProjectedAt = new(2026, 10, 30, 2, 0, 0, TimeSpan.Zero);

    private static Result<LedgerEntry> Create(
        string? direction = "credit",
        decimal amount = 10m,
        string? currency = "BRL",
        Guid? transactionId = null,
        Guid? accountId = null) =>
        LedgerEntry.Create(transactionId ?? TransactionId, accountId ?? AccountId, direction, amount, currency, OccurredAt, ProjectedAt);

    [Fact]
    public void Credit_is_a_positive_entry()
    {
        var entry = Create("credit", 150.75m).Value;

        entry.TransactionId.ShouldBe(TransactionId);
        entry.AccountId.ShouldBe(AccountId);
        entry.SignedAmount.ShouldBe(150.75m);
        entry.Credit.ShouldBe(150.75m);
        entry.Debit.ShouldBe(0m);
        entry.ProjectedAt.ShouldBe(ProjectedAt);
    }

    [Fact]
    public void Debit_is_a_negative_entry()
    {
        var entry = Create("debit", 30m).Value;

        entry.SignedAmount.ShouldBe(-30m);
        entry.Credit.ShouldBe(0m);
        entry.Debit.ShouldBe(30m);
    }

    [Fact]
    public void Instant_is_normalized_to_utc_and_defines_the_business_date()
    {
        var entry = Create().Value;

        entry.OccurredAt.ShouldBe(OccurredAt);
        entry.OccurredAt.Offset.ShouldBe(TimeSpan.Zero);
        entry.BusinessDate.ShouldBe(new DateOnly(2026, 10, 30));
    }

    [Fact]
    public void Missing_identifiers_are_rejected()
    {
        Create(transactionId: Guid.Empty).Error.ShouldBe(LedgerErrors.MissingIdentifiers);
        Create(accountId: Guid.Empty).Error.ShouldBe(LedgerErrors.MissingIdentifiers);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Non_positive_amount_is_rejected(decimal amount)
    {
        Create(amount: amount).Error!.Code.ShouldBe("ledger.invalid_amount");
    }

    [Fact]
    public void Unsupported_currency_is_rejected()
    {
        Create(currency: "USD").Error!.Code.ShouldBe("ledger.unsupported_currency");
    }

    [Fact]
    public void Unknown_direction_is_rejected()
    {
        Create(direction: "transfer").Error!.Code.ShouldBe("ledger.unknown_direction");
    }
}
