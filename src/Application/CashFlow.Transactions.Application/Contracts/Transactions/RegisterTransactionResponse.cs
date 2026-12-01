namespace CashFlow.Transactions.Application.Contracts.Transactions;

public sealed record RegisterTransactionResponse(TransactionResponse Transaction, bool Replayed);
