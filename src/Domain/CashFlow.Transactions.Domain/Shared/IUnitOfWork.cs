using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Domain.Shared;

public interface IUnitOfWork
{
    IAccountRepository AccountRepository { get; }

    ITransactionRepository TransactionRepository { get; }

    Task CommitAsync(CancellationToken cancellationToken);

    void Reset();
}
