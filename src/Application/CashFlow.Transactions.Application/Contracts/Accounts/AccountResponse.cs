using CashFlow.Transactions.Application.Accounts.Services;

namespace CashFlow.Transactions.Application.Contracts.Accounts;

public sealed record AccountResponse(
    Guid Id,
    string HolderName,
    string HolderDocumentMasked,
    decimal Balance,
    decimal OverdraftLimit,
    string Status,
    DateTimeOffset CreatedAt)
{
    public static AccountResponse From(AccountDetails details) => new(
        details.Account.Id,
        details.Account.HolderName.Value,
        details.Document.Masked,
        details.Account.Balance.Amount,
        details.Account.OverdraftLimit.Value.Amount,
        details.Account.Status.ToString(),
        details.Account.CreatedAt);
}
