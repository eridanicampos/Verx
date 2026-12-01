using CashFlow.Transactions.Domain.Accounts;

namespace CashFlow.Transactions.Application.Accounts.Services;

// Conta acompanhada do documento do titular já decifrado.
public sealed record AccountDetails(Account Account, Document Document);
