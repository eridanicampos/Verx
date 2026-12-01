using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Application.Transactions.Services;

// "Replayed" indica que a Idempotency-Key já havia sido processada e o lançamento original foi devolvido.
public sealed record TransactionRegistration(Transaction Transaction, bool Replayed);
