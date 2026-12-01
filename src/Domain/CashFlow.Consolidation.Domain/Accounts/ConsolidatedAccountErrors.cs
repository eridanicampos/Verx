using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Consolidation.Domain.Accounts;

public static class ConsolidatedAccountErrors
{
    public static readonly Error MissingIdentifier =
        Error.Validation("account.missing_identifier", "AccountId ausente.");
}
