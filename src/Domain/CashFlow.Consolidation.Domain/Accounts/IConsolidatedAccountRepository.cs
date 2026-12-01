namespace CashFlow.Consolidation.Domain.Accounts;

public interface IConsolidatedAccountRepository
{
    // Mantém a menor data de abertura e a maior data de último lançamento já vistas para a conta.
    Task UpsertAsync(ConsolidatedAccount account, CancellationToken cancellationToken);
}
