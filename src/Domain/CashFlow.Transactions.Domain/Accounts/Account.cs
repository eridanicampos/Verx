using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Domain.Accounts;

public sealed class Account : AggregateRoot
{
    private Account()
    {
    }

    public HolderName HolderName { get; private set; } = null!;

    // Documento do titular cifrado e o seu índice cego (unicidade sem expor o dado): ambos são
    // produzidos fora do domínio e opacos para ele.
    public string HolderDocument { get; private set; } = string.Empty;

    public string HolderDocumentHash { get; private set; } = string.Empty;

    public Money Balance { get; private set; } = Money.Zero;

    public OverdraftLimit OverdraftLimit { get; private set; } = OverdraftLimit.None;

    public AccountStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public long Version { get; private set; }

    public static Account Open(
        Guid id,
        HolderName holderName,
        string encryptedDocument,
        string documentHash,
        OverdraftLimit overdraftLimit,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptedDocument);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentHash);

        var account = new Account
        {
            Id = id,
            HolderName = holderName,
            HolderDocument = encryptedDocument,
            HolderDocumentHash = documentHash,
            OverdraftLimit = overdraftLimit,
            Balance = Money.Zero,
            Status = AccountStatus.Active,
            CreatedAt = now,
            Version = 0,
        };
        account.Raise(new AccountOpened(id, now));
        return account;
    }

    // Único ponto de criação de lançamentos: o saldo e o lançamento mudam juntos ou não mudam.
    public Result<Transaction> Register(
        Guid transactionId,
        TransactionType type,
        TransactionAmount amount,
        TransactionDescription? description,
        IdempotencyKey idempotencyKey,
        DateTimeOffset now)
    {
        if (Status != AccountStatus.Active)
        {
            return AccountErrors.Inactive;
        }

        var newBalance = type == TransactionType.Credit ? Balance + amount.Value : Balance - amount.Value;
        if (type == TransactionType.Debit && !OverdraftLimit.Covers(newBalance))
        {
            return AccountErrors.InsufficientFunds;
        }

        Balance = newBalance;
        Version++;

        var transaction = Transaction.Create(transactionId, Id, type, amount, description, idempotencyKey, newBalance, now);
        Raise(new TransactionRegistered(transaction.Id, Id, type, amount.Value, now));
        return transaction;
    }

    public void Block() => Status = AccountStatus.Blocked;
}
