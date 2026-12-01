using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.UnitTests.Support;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class AccountTests
{
    private static readonly DateTimeOffset Now = Samples.Now;

    [Fact]
    public void Opened_account_is_active_with_zero_balance_and_raises_account_opened()
    {
        var id = Guid.NewGuid();

        var account = Account.Open(id, HolderName.Create("Maria").Value, "cipher", "hash", OverdraftLimit.Create(100m).Value, Now);

        account.Id.ShouldBe(id);
        account.Status.ShouldBe(AccountStatus.Active);
        account.Balance.ShouldBe(Money.Zero);
        account.OverdraftLimit.Value.Amount.ShouldBe(100m);
        account.HolderDocument.ShouldBe("cipher");
        account.HolderDocumentHash.ShouldBe("hash");
        account.CreatedAt.ShouldBe(Now);
        account.Version.ShouldBe(0);
        account.DomainEvents.ShouldHaveSingleItem().ShouldBe(new AccountOpened(id, Now));
    }

    [Theory]
    [InlineData("", "hash")]
    [InlineData("cipher", " ")]
    public void Account_cannot_be_opened_without_the_protected_document(string cipher, string hash)
    {
        Should.Throw<ArgumentException>(() =>
            Account.Open(Guid.NewGuid(), HolderName.Create("Maria").Value, cipher, hash, OverdraftLimit.None, Now));
    }

    [Fact]
    public void Credit_increases_balance_and_version()
    {
        var account = Samples.OpenAccount();

        var result = account.Register(Guid.NewGuid(), TransactionType.Credit, Samples.Amount(100m), Samples.Description("dep"), Samples.Key(), Now);

        result.IsSuccess.ShouldBeTrue();
        account.Balance.Amount.ShouldBe(100m);
        account.Version.ShouldBe(1);
        result.Value.BalanceAfter.Amount.ShouldBe(100m);
        result.Value.SignedAmount.Amount.ShouldBe(100m);
    }

    [Fact]
    public void Debit_within_overdraft_is_allowed()
    {
        var account = Samples.OpenAccount(overdraft: 50);

        var result = account.Register(Guid.NewGuid(), TransactionType.Debit, Samples.Amount(50m), null, Samples.Key(), Now);

        result.IsSuccess.ShouldBeTrue();
        account.Balance.Amount.ShouldBe(-50m);
        result.Value.SignedAmount.Amount.ShouldBe(-50m);
    }

    [Fact]
    public void Debit_beyond_overdraft_is_rejected_without_side_effects()
    {
        var account = Samples.OpenAccount(overdraft: 50);
        account.ClearDomainEvents();

        var result = account.Register(Guid.NewGuid(), TransactionType.Debit, Samples.Amount(50.01m), null, Samples.Key(), Now);

        result.Error.ShouldBe(AccountErrors.InsufficientFunds);
        account.Balance.ShouldBe(Money.Zero);
        account.Version.ShouldBe(0);
        account.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Blocked_account_rejects_transactions()
    {
        var account = Samples.OpenAccount();
        account.Block();

        var result = account.Register(Guid.NewGuid(), TransactionType.Credit, Samples.Amount(1m), null, Samples.Key(), Now);

        result.Error.ShouldBe(AccountErrors.Inactive);
        account.Balance.ShouldBe(Money.Zero);
    }

    [Fact]
    public void Registered_transaction_carries_the_request_data_and_the_resulting_balance()
    {
        var account = Samples.OpenAccount();
        var transactionId = Guid.NewGuid();

        var transaction = account.Register(transactionId, TransactionType.Credit, Samples.Amount(10m), Samples.Description(" Depósito "), Samples.Key("k-9"), Now).Value;

        transaction.Id.ShouldBe(transactionId);
        transaction.AccountId.ShouldBe(account.Id);
        transaction.Type.ShouldBe(TransactionType.Credit);
        transaction.Amount.Amount.ShouldBe(10m);
        transaction.Description!.Value.ShouldBe("Depósito");
        transaction.IdempotencyKey.ShouldBe(Samples.Key("k-9"));
        transaction.OccurredAt.ShouldBe(Now);
        transaction.BalanceAfter.ShouldBe(account.Balance);
        transaction.RequestFingerprint.Length.ShouldBe(64);
    }

    [Fact]
    public void Registering_raises_transaction_registered_with_the_transaction_data()
    {
        var account = Samples.OpenAccount();
        account.ClearDomainEvents();

        var credit = account.Register(Guid.NewGuid(), TransactionType.Credit, Samples.Amount(5m), null, Samples.Key(), Now).Value;

        account.DomainEvents.ShouldHaveSingleItem().ShouldBe(
            new TransactionRegistered(credit.Id, account.Id, TransactionType.Credit, Money.Create(5m).Value, Now));
    }

    [Fact]
    public void Balance_after_follows_each_transaction_in_sequence()
    {
        var account = Samples.OpenAccount(overdraft: 100);

        var first = account.Register(Guid.NewGuid(), TransactionType.Credit, Samples.Amount(30m), null, Samples.Key("a"), Now).Value;
        var second = account.Register(Guid.NewGuid(), TransactionType.Debit, Samples.Amount(45.5m), null, Samples.Key("b"), Now).Value;

        first.BalanceAfter.Amount.ShouldBe(30m);
        second.BalanceAfter.Amount.ShouldBe(-15.5m);
        account.Version.ShouldBe(2);
        account.DomainEvents.OfType<TransactionRegistered>().Count().ShouldBe(2);
    }
}
