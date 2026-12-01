namespace CashFlow.Transactions.Domain.Transactions;

// Posição no extrato (ordem: OccurredAt desc, Id desc) a partir da qual a próxima página continua.
public readonly record struct TransactionCursor(DateTimeOffset OccurredAt, Guid Id);
