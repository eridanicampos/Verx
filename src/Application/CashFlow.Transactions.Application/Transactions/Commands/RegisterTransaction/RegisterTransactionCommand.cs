using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.Transactions.Application.Contracts.Transactions;

namespace CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;

// Carrega os valores crus da requisição (campo "type" e header Idempotency-Key como texto): a camada
// de apresentação não valida nada e as regras ficam nos Value Objects do domínio.
public sealed record RegisterTransactionCommand(
    Guid AccountId,
    string? Type,
    decimal Amount,
    string? Description,
    string? IdempotencyKey)
    : ICommand<RegisterTransactionResponse>;
