namespace CashFlow.Transactions.Domain.Accounts;

public interface IAccountRepository
{
    Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsByDocumentHashAsync(string documentHash, CancellationToken cancellationToken);

    void Add(Account account);
}
