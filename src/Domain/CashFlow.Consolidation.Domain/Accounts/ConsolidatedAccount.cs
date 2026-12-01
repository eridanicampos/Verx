using CashFlow.BuildingBlocks.Domain;
using CashFlow.Consolidation.Domain.Ledger;

namespace CashFlow.Consolidation.Domain.Accounts;

// Conta como a consolidação a conhece: quando foi aberta e quando recebeu o último lançamento.
public sealed class ConsolidatedAccount
{
    private ConsolidatedAccount()
    {
    }

    public Guid AccountId { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? LastEntryAt { get; private set; }

    public static Result<ConsolidatedAccount> Open(Guid accountId, DateTimeOffset openedAt)
    {
        if (accountId == Guid.Empty)
        {
            return ConsolidatedAccountErrors.MissingIdentifier;
        }

        return Restore(accountId, openedAt.ToUniversalTime(), null);
    }

    // Os eventos podem chegar fora de ordem: um lançamento pode ser a primeira notícia da conta.
    public static ConsolidatedAccount TouchedBy(LedgerEntry entry) =>
        Restore(entry.AccountId, entry.OccurredAt, entry.OccurredAt);

    public static ConsolidatedAccount Restore(Guid accountId, DateTimeOffset openedAt, DateTimeOffset? lastEntryAt) => new()
    {
        AccountId = accountId,
        OpenedAt = openedAt,
        LastEntryAt = lastEntryAt,
    };
}
