using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Accounts;

namespace CashFlow.Transactions.Application.Accounts.Services;

public interface IAccountService
{
    Task<Result<AccountDetails>> OpenAsync(
        HolderName holderName,
        Document document,
        OverdraftLimit overdraftLimit,
        CancellationToken cancellationToken);

    Task<Result<AccountDetails>> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
