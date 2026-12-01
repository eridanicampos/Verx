using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.UnitTests.Support;

// Objetos de domínio válidos para montar cenários; cada Value Object tem os seus próprios testes.
internal static class Samples
{
    public static readonly DateTimeOffset Now = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    public static Account OpenAccount(decimal overdraft = 0, Guid? id = null) => Account.Open(
        id ?? Guid.NewGuid(),
        HolderName.Create("Maria").Value,
        "cipher",
        "hash",
        OverdraftLimit.Create(overdraft).Value,
        Now);

    public static TransactionAmount Amount(decimal value) => TransactionAmount.Create(value).Value;

    public static IdempotencyKey Key(string value = "key-1") => IdempotencyKey.Create(value).Value;

    public static TransactionDescription? Description(string? value) => TransactionDescription.Create(value).Value;

    public static Transaction Credit(Account account, decimal amount, string key = "key-1", DateTimeOffset? at = null) =>
        account.Register(Guid.NewGuid(), TransactionType.Credit, Amount(amount), Description("Depósito"), Key(key), at ?? Now).Value;
}
