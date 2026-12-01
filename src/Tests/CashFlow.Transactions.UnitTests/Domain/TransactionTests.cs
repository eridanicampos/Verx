using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.UnitTests.Support;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class TransactionTests
{
    private static Transaction Registered(decimal amount = 100m, string? description = "Depósito") =>
        Samples.OpenAccount().Register(
            Guid.NewGuid(),
            TransactionType.Credit,
            Samples.Amount(amount),
            Samples.Description(description),
            Samples.Key(),
            Samples.Now).Value;

    [Fact]
    public void Same_type_amount_and_description_is_the_same_request()
    {
        var transaction = Registered();

        transaction.IsSameRequest(TransactionType.Credit, Samples.Amount(100.00m), Samples.Description(" Depósito ")).ShouldBeTrue();
    }

    [Fact]
    public void Any_difference_in_the_payload_is_another_request()
    {
        var transaction = Registered();

        transaction.IsSameRequest(TransactionType.Debit, Samples.Amount(100m), Samples.Description("Depósito")).ShouldBeFalse();
        transaction.IsSameRequest(TransactionType.Credit, Samples.Amount(100.01m), Samples.Description("Depósito")).ShouldBeFalse();
        transaction.IsSameRequest(TransactionType.Credit, Samples.Amount(100m), Samples.Description("Outro")).ShouldBeFalse();
        transaction.IsSameRequest(TransactionType.Credit, Samples.Amount(100m), null).ShouldBeFalse();
    }

    [Fact]
    public void Missing_description_matches_missing_description()
    {
        Registered(description: null).IsSameRequest(TransactionType.Credit, Samples.Amount(100m), Samples.Description("  ")).ShouldBeTrue();
    }

    [Fact]
    public void Signed_amount_follows_the_type()
    {
        var account = Samples.OpenAccount(overdraft: 100);

        var debit = account.Register(Guid.NewGuid(), TransactionType.Debit, Samples.Amount(40m), null, Samples.Key(), Samples.Now).Value;

        debit.Amount.Amount.ShouldBe(40m);
        debit.SignedAmount.Amount.ShouldBe(-40m);
    }

    [Fact]
    public void Cursor_is_the_position_of_the_transaction_in_the_statement()
    {
        var transaction = Registered();

        transaction.Cursor.ShouldBe(new TransactionCursor(transaction.OccurredAt, transaction.Id));
    }
}
